// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Net;
using System.Security.Claims;
using System.Threading.Tasks;
using Finbuckle.MultiTenant.Abstractions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NetTestRegimentation.XUnit.Logging;
using Whipstaff.EntityFramework.MultiTenancy.SingleDatabase;
using Whipstaff.Finbuckle.AspNetCore.MultiTenancy;
using Whipstaff.MultiTenancy;
using Xunit;

namespace Whipstaff.UnitTests.Finbuckle.AspNetCore.MultiTenancy
{
    /// <summary>Unit Tests for the Finbuckle tenant resolution extensions.</summary>
    public static class TenantResolutionExtensionsTests
    {
        /// <summary>Unit Tests for the UseLookupTenantMembershipValidation method.</summary>
        public sealed class UseLookupTenantMembershipValidationMethod : TestWithLoggingBase
        {
            /// <summary>
            /// Initializes a new instance of the <see cref="UseLookupTenantMembershipValidationMethod"/> class.
            /// </summary>
            /// <param name="output">XUnit test output helper instance.</param>
            public UseLookupTenantMembershipValidationMethod(ITestOutputHelper output)
                : base(output)
            {
            }

            /// <summary>Signed in users can only use a tenant they belong to.</summary>
            /// <param name="entraId">The user's Entra tenant ID.</param>
            /// <param name="expectedStatus">The expected response status.</param>
            /// <returns>The test task.</returns>
            [Theory]
            [InlineData("e8d07018-b993-4415-a986-293492239457", StatusCodes.Status200OK)]
            [InlineData("9232d548-f503-4635-a6bf-6c185db7e46f", StatusCodes.Status403Forbidden)]
            public async Task ValidatesMembershipAsync(string entraId, int expectedStatus)
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.HostPrefix, LoggerFactory);
                await environment.Factory.SeedAsync(TenantLookupSource.EntraTenantId, "e8d07018-b993-4415-a986-293492239457");
                environment.RequestServices.GetRequiredService<IMultiTenantContextSetter>().MultiTenantContext =
                    new MultiTenantContext<TenantInfo>(new TenantInfo { Id = "tenant-1", Identifier = "canonical" });
                var context = new DefaultHttpContext
                {
                    RequestServices = environment.RequestServices,
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("tid", entraId) }, "test")),
                };
                var app = new ApplicationBuilder(environment.RequestServices);
                _ = app.UseLookupTenantMembershipValidation(TenantLookupSource.EntraTenantId);
                app.Run(_ => Task.CompletedTask);

                await app.Build()(context);

                Assert.Equal(expectedStatus, context.Response.StatusCode);
            }

            /// <summary>Host names do not prove membership.</summary>
            [Fact]
            public void RejectsHostPrefixSource()
            {
                var app = new ApplicationBuilder(new ServiceCollection().BuildServiceProvider());

                _ = Assert.Throws<ArgumentOutOfRangeException>(() => app.UseLookupTenantMembershipValidation(TenantLookupSource.HostPrefix));
            }
        }

        /// <summary>Unit Tests for the AddLookupTenantResolution method.</summary>
        public sealed class AddLookupTenantResolutionMethod : TestWithLoggingBase
        {
            /// <summary>
            /// Initializes a new instance of the <see cref="AddLookupTenantResolutionMethod"/> class.
            /// </summary>
            /// <param name="output">XUnit test output helper instance.</param>
            public AddLookupTenantResolutionMethod(ITestOutputHelper output)
                : base(output)
            {
            }

            /// <summary>The tenant guard receives the tenant resolved for the request.</summary>
            [Fact]
            public void SuppliesResolvedTenantToIsolation()
            {
                var services = new ServiceCollection();
                _ = services.AddSingleton(LoggerFactory);
                _ = services.AddLogging();
                _ = services.AddLookupTenantResolution(_ => { }, TenantLookupSource.Email);
                using var provider = services.BuildServiceProvider();
                using var scope = provider.CreateScope();
                var identifier = scope.ServiceProvider.GetRequiredService<ITenantIdentifierProvider<Guid>>();
                _ = Assert.Throws<InvalidOperationException>(() => identifier.TenantId);

                var tenantId = Guid.NewGuid();
                scope.ServiceProvider.GetRequiredService<IMultiTenantContextSetter>().MultiTenantContext =
                    new MultiTenantContext<TenantInfo>(new TenantInfo { Id = tenantId.ToString(), Identifier = "canonical" });

                Assert.Equal(tenantId, identifier.TenantId);
                Assert.NotNull(scope.ServiceProvider.GetRequiredService<TenantGuardSaveChangesInterceptor<Guid>>());
            }

            /// <summary>Resolves each supported lookup source to the canonical tenant.</summary>
            /// <param name="source">The lookup source.</param>
            /// <param name="claimType">The identity claim type.</param>
            /// <param name="storedValue">The stored lookup value.</param>
            /// <param name="requestValue">The incoming lookup value.</param>
            /// <returns>The test task.</returns>
            [Theory]
            [InlineData(TenantLookupSource.EntraTenantId, "tid", "e8d07018-b993-4415-a986-293492239457", "E8D07018-B993-4415-A986-293492239457")]
            [InlineData(TenantLookupSource.EntraTenantId, "http://schemas.microsoft.com/identity/claims/tenantid", "e8d07018-b993-4415-a986-293492239457", "e8d07018-b993-4415-a986-293492239457")]
            [InlineData(TenantLookupSource.Email, "email", "user@example.com", "User@Example.Com")]
            [InlineData(TenantLookupSource.Email, ClaimTypes.Email, "user@example.com", "user@example.com")]
            [InlineData(TenantLookupSource.HostPrefix, "", "customer", "CUSTOMER.example.com")]
            public async Task ResolvesConfiguredLookupAsync(TenantLookupSource source, string claimType, string storedValue, string requestValue)
            {
                await using var environment = new TenantResolutionTestEnvironment(source, LoggerFactory);
                await environment.Factory.SeedAsync(source, storedValue);
                var context = new DefaultHttpContext { RequestServices = environment.RequestServices };
                if (source == TenantLookupSource.HostPrefix)
                {
                    context.Request.Host = new HostString(requestValue, 443);
                }
                else
                {
                    context.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(claimType, requestValue) }, "test"));
                }

                var result = await environment.Resolver.ResolveAsync(context);
                Assert.Equal("tenant-1", result.TenantInfo?.Id);
                Assert.Equal("canonical", result.TenantInfo?.Identifier);
            }

            /// <summary>Email domains only resolve when the user's directory also belongs to the tenant.</summary>
            /// <param name="directory">The tid claim.</param>
            /// <param name="expectedId">The expected tenant ID, if any.</param>
            /// <returns>The test task.</returns>
            [Theory]
            [InlineData("e8d07018-b993-4415-a986-293492239457", "tenant-1")]
            [InlineData("9232d548-f503-4635-a6bf-6c185db7e46f", null)]
            public async Task ResolvesPinnedEmailDomainAsync(string directory, string? expectedId)
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.EmailDomain, LoggerFactory);
                await environment.Factory.SeedAsync(TenantLookupSource.EmailDomain, "example.com");
                await using (var database = environment.Factory.CreateDbContext())
                {
                    _ = await database.Lookups.AddAsync(new TenantLookup { Source = TenantLookupSource.EntraTenantId, Value = TenantLookup.Normalize(TenantLookupSource.EntraTenantId, "e8d07018-b993-4415-a986-293492239457"), TenantId = "tenant-1" }, TestContext.Current.CancellationToken);
                    _ = await database.SaveChangesAsync(TestContext.Current.CancellationToken);
                }

                var context = new DefaultHttpContext
                {
                    RequestServices = environment.RequestServices,
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("email", "user@Example.com"), new Claim("tid", directory) }, "test")),
                };

                var result = await environment.Resolver.ResolveAsync(context);

                Assert.Equal(expectedId, result.TenantInfo?.Id);
            }

            /// <summary>A verified owner of a pinned domain has its directory registered.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task AutoRegistersDirectoryAsync()
            {
                await using var environment = new TenantResolutionTestEnvironment(
                    TenantLookupSource.EmailDomain,
                    LoggerFactory,
                    services => _ = services.AddEntraDirectoryAutoRegistration());
                await environment.Factory.SeedAsync(TenantLookupSource.EmailDomain, "example.com");
                var context = new DefaultHttpContext
                {
                    RequestServices = environment.RequestServices,
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("email", "user@example.com"), new Claim("tid", "e8d07018-b993-4415-a986-293492239457"), new Claim("xms_edov", "true") }, "test")),
                };

                var result = await environment.Resolver.ResolveAsync(context);

                Assert.Equal("tenant-1", result.TenantInfo?.Id);
            }

            /// <summary>Rejects claims from unauthenticated identities.</summary>
            /// <param name="source">The lookup source.</param>
            /// <returns>The test task.</returns>
            [Theory]
            [InlineData(TenantLookupSource.Email)]
            [InlineData(TenantLookupSource.EntraTenantId)]
            public async Task UnauthenticatedClaimsDoNotResolveAsync(TenantLookupSource source)
            {
                await using var environment = new TenantResolutionTestEnvironment(source, LoggerFactory);
                var context = new DefaultHttpContext { RequestServices = environment.RequestServices };
                var claim = source == TenantLookupSource.Email
                    ? new Claim("email", "user@example.com")
                    : new Claim("tid", "e8d07018-b993-4415-a986-293492239457");
                await environment.Factory.SeedAsync(source, claim.Value);
                context.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { claim }));
                var result = await environment.Resolver.ResolveAsync(context);
                Assert.Null(result.TenantInfo);
            }

            /// <summary>Rejects hosts outside the configured domain without trusting forwarded headers.</summary>
            /// <param name="host">The incoming host.</param>
            /// <returns>The test task.</returns>
            [Theory]
            [InlineData("customer.evil.example.com")]
            [InlineData("customer.example.com.attacker.test")]
            [InlineData("example.com")]
            public async Task UntrustedHostsAndForwardedHeadersDoNotResolveAsync(string host)
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.HostPrefix, LoggerFactory);
                await environment.Factory.SeedAsync(TenantLookupSource.HostPrefix, "customer");
                var context = new DefaultHttpContext { RequestServices = environment.RequestServices };
                context.Request.Host = new HostString(host);
                context.Request.Headers["X-Forwarded-Host"] = "customer.example.com";
                var result = await environment.Resolver.ResolveAsync(context);
                Assert.Null(result.TenantInfo);
            }

            /// <summary>Accepts a forwarded host only after trusted proxy processing.</summary>
            /// <param name="remoteAddress">The direct peer address.</param>
            /// <param name="expectedId">The expected tenant ID, if any.</param>
            /// <returns>The test task.</returns>
            [Theory]
            [InlineData("192.0.2.10", "tenant-1")]
            [InlineData("192.0.2.11", null)]
            public async Task ForwardedHostRequiresTrustedProxyAsync(string remoteAddress, string? expectedId)
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.HostPrefix, LoggerFactory);
                await environment.Factory.SeedAsync(TenantLookupSource.HostPrefix, "customer");
                var context = new DefaultHttpContext { RequestServices = environment.RequestServices };
                context.Connection.RemoteIpAddress = IPAddress.Parse(remoteAddress);
                context.Request.Host = new HostString("internal.invalid");
                context.Request.Headers["X-Forwarded-Host"] = "customer.example.com";
                var options = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedHost };
                options.KnownProxies.Add(IPAddress.Parse("192.0.2.10"));
                string? resolvedId = null;
                var middleware = new ForwardedHeadersMiddleware(
                    async httpContext =>
                    {
                        resolvedId = (await environment.Resolver.ResolveAsync(httpContext)).TenantInfo?.Id;
                    },
                    LoggerFactory,
                    Options.Create(options));
                await middleware.Invoke(context);
                Assert.Equal(expectedId, resolvedId);
            }

            /// <summary>Rejects conflicting authenticated email claims instead of choosing one.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task ConflictingClaimsDoNotResolveAsync()
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.Email, LoggerFactory);
                await environment.Factory.SeedAsync(TenantLookupSource.Email, "user@example.com");
                var context = new DefaultHttpContext { RequestServices = environment.RequestServices };
                var claims = new[]
                {
                    new Claim("email", "user@example.com"),
                    new Claim(ClaimTypes.Email, "other@example.com"),
                };
                context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
                var result = await environment.Resolver.ResolveAsync(context);
                Assert.Null(result.TenantInfo);
            }
        }
    }
}
