// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Linq;
using System.Net;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NetTestRegimentation;
using NetTestRegimentation.XUnit.Logging;
using Whipstaff.MultiTenancy;
using Whipstaff.MultiTenancy.AspNetCore;
using Xunit;

namespace Whipstaff.UnitTests.MultiTenancy.AspNetCore
{
    /// <summary>Unit Tests for the standalone tenant resolution middleware.</summary>
    public static class TenantResolutionMiddlewareTests
    {
        /// <summary>Unit Tests for the constructor.</summary>
        public sealed class ConstructorMethod : TestWithLoggingBase, ITestConstructorMethod
        {
            /// <summary>
            /// Initializes a new instance of the <see cref="ConstructorMethod"/> class.
            /// </summary>
            /// <param name="output">XUnit test output helper instance.</param>
            public ConstructorMethod(ITestOutputHelper output)
                : base(output)
            {
            }

            /// <inheritdoc />
            [Fact]
            public void ReturnsInstance()
            {
                var options = Options.Create(new TenantResolutionOptions { Source = TenantLookupSource.Email });

                var instance = new TenantResolutionMiddleware(_ => Task.CompletedTask, options, LoggerFactory.CreateLogger<TenantResolutionMiddleware>());

                Assert.NotNull(instance);
            }

            /// <summary>Middleware rejects invalid options even when they are overridden after registration.</summary>
            [Fact]
            public void RejectsInvalidOptions()
            {
                var options = Options.Create(new TenantResolutionOptions { Source = TenantLookupSource.HostPrefix });
                _ = Assert.Throws<ArgumentException>(() => new TenantResolutionMiddleware(_ => Task.CompletedTask, options, LoggerFactory.CreateLogger<TenantResolutionMiddleware>()));
            }
        }

        /// <summary>Unit Tests for the InvokeAsync method.</summary>
        public sealed class InvokeAsyncMethod : TestWithLoggingBase
        {
            private const string Directory = "e8d07018-b993-4415-a986-293492239457";

            /// <summary>
            /// Initializes a new instance of the <see cref="InvokeAsyncMethod"/> class.
            /// </summary>
            /// <param name="output">XUnit test output helper instance.</param>
            public InvokeAsyncMethod(ITestOutputHelper output)
                : base(output)
            {
            }

            /// <summary>Resolves all supported lookup sources and exposes the current tenant downstream.</summary>
            /// <param name="source">The lookup source.</param>
            /// <param name="claimType">The identity claim type.</param>
            /// <param name="storedValue">The stored lookup key.</param>
            /// <param name="requestValue">The incoming lookup value.</param>
            /// <returns>The test task.</returns>
            [Theory]
            [InlineData(TenantLookupSource.EntraTenantId, "tid", "e8d07018-b993-4415-a986-293492239457", "E8D07018-B993-4415-A986-293492239457")]
            [InlineData(TenantLookupSource.EntraTenantId, "http://schemas.microsoft.com/identity/claims/tenantid", "e8d07018-b993-4415-a986-293492239457", "e8d07018-b993-4415-a986-293492239457")]
            [InlineData(TenantLookupSource.Email, "email", "user@example.com", "User@Example.Com")]
            [InlineData(TenantLookupSource.Email, ClaimTypes.Email, "user@example.com", "user@example.com")]
            [InlineData(TenantLookupSource.HostPrefix, "", "customer", "CUSTOMER.example.com")]
            public async Task ResolvesTenantAsync(TenantLookupSource source, string claimType, string storedValue, string requestValue)
            {
                await using var environment = new TenantResolutionTestEnvironment(source, LoggerFactory);
                await environment.SeedAsync(source, storedValue);
                var context = environment.CreateContext();
                if (source == TenantLookupSource.HostPrefix)
                {
                    context.Request.Host = new HostString(requestValue, 443);
                }
                else
                {
                    context.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(claimType, requestValue) }, "test"));
                }

                int? seenId = null;
                string? seenName = null;
                await environment.RunAsync(context, httpContext =>
                {
                    var tenant = httpContext.RequestServices.GetRequiredService<CurrentTenant>();
                    seenId = tenant.Id;
                    seenName = tenant.Name;
                    return Task.CompletedTask;
                });
                Assert.Equal(TenantResolutionTestEnvironment.TenantId, seenId);
                Assert.Equal("Customer", seenName);
                Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
                Assert.Null(environment.CurrentTenant.Id);
                Assert.Null(environment.CurrentTenant.Name);
            }

            /// <summary>Anonymous requests are challenged when the tenant depends on who signs in.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task ChallengesAnonymousRequestAsync()
            {
                await using var environment = new TenantResolutionTestEnvironment(
                    TenantLookupSource.Email,
                    LoggerFactory,
                    services => _ = services.AddAuthentication("cookie").AddCookie("cookie"));
                var context = environment.CreateContext();
                var invoked = false;

                await environment.RunAsync(context, _ =>
                {
                    invoked = true;
                    return Task.CompletedTask;
                });

                Assert.False(invoked);
                Assert.Equal(StatusCodes.Status302Found, context.Response.StatusCode);
            }

            /// <summary>Endpoints can opt out of needing a tenant.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task SkipsMarkedEndpointAsync()
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.Email, LoggerFactory);
                var context = environment.CreateContext();
                context.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(new SkipTenantResolutionAttribute()), "health"));
                var invoked = false;

                await environment.RunAsync(context, _ =>
                {
                    invoked = true;
                    return Task.CompletedTask;
                });

                Assert.True(invoked);
                Assert.Null(environment.CurrentTenant.Id);
            }

            /// <summary>Signed in users can only use a tenant they belong to.</summary>
            /// <param name="email">The user's email, or null for an anonymous request.</param>
            /// <param name="expectedStatus">The expected response status.</param>
            /// <returns>The test task.</returns>
            [Theory]
            [InlineData("member@example.com", StatusCodes.Status200OK)]
            [InlineData("outsider@example.com", StatusCodes.Status403Forbidden)]
            [InlineData("", StatusCodes.Status403Forbidden)]
            [InlineData(null, StatusCodes.Status200OK)]
            public async Task ValidatesMembershipAsync(string? email, int expectedStatus)
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.HostPrefix, LoggerFactory);
                await environment.SeedAsync(TenantLookupSource.HostPrefix, "customer");
                await using (var database = environment.Factory.CreateDbContext())
                {
                    _ = await database.Lookups.AddAsync(
                        new TenantLookup
                        {
                            Source = TenantLookupSource.Email,
                            Value = TenantLookup.Normalize(TenantLookupSource.Email, "member@example.com"),
                            TenantId = TenantResolutionTestEnvironment.TenantId,
                        },
                        TestContext.Current.CancellationToken);

                    _ = await database.SaveChangesAsync(TestContext.Current.CancellationToken);
                }

                var context = environment.CreateContext();
                context.Request.Host = new HostString("customer.example.com");
                if (email != null)
                {
                    context.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("email", email) }, "test"));
                }

                await environment.BuildMembershipPipeline(TenantLookupSource.Email, _ => Task.CompletedTask)(context);

                Assert.Equal(expectedStatus, context.Response.StatusCode);
            }

            /// <summary>Email claims only select a tenant whose pinned domain and directory match.</summary>
            /// <param name="source">The lookup source.</param>
            /// <param name="email">The email claim.</param>
            /// <param name="directory">The tid claim, if any.</param>
            /// <param name="expectedStatus">The expected response status.</param>
            /// <returns>The test task.</returns>
            [Theory]
            [InlineData(TenantLookupSource.EmailDomain, "anyone@Example.COM.", null, StatusCodes.Status200OK)]
            [InlineData(TenantLookupSource.EmailDomain, "anyone@example.org", null, StatusCodes.Status200OK)]
            [InlineData(TenantLookupSource.EmailDomain, "anyone@sub.example.com", null, StatusCodes.Status404NotFound)]
            [InlineData(TenantLookupSource.EmailDomain, "not-an-email", null, StatusCodes.Status404NotFound)]
            [InlineData(TenantLookupSource.EmailDomain, "anyone@example.com", "e8d07018-b993-4415-a986-293492239457", StatusCodes.Status200OK)]
            [InlineData(TenantLookupSource.EmailDomain, "anyone@example.com", "9232d548-f503-4635-a6bf-6c185db7e46f", StatusCodes.Status404NotFound)]
            [InlineData(TenantLookupSource.EmailDomain, "anyone@example.com", "invalid", StatusCodes.Status404NotFound)]
            [InlineData(TenantLookupSource.Email, "user@example.com", "9232d548-f503-4635-a6bf-6c185db7e46f", StatusCodes.Status404NotFound)]
            public async Task PinsEmailToDomainAndDirectoryAsync(TenantLookupSource source, string email, string? directory, int expectedStatus)
            {
                await using var environment = new TenantResolutionTestEnvironment(source, LoggerFactory);
                await environment.SeedAsync(source, source == TenantLookupSource.Email ? "user@example.com" : "example.com");
                await environment.AddLookupAsync(TenantLookupSource.EmailDomain, "example.org");
                await environment.AddLookupAsync(TenantLookupSource.EntraTenantId, "e8d07018-b993-4415-a986-293492239457");
                var identity = new ClaimsIdentity(new[] { new Claim("email", email) }, "test");
                if (directory != null)
                {
                    identity.AddClaim(new Claim("tid", directory));
                }

                var context = environment.CreateContext();
                context.User = new ClaimsPrincipal(identity);

                await environment.RunAsync(context, _ => Task.CompletedTask);

                Assert.Equal(expectedStatus, context.Response.StatusCode);
            }

            /// <summary>A verified owner of a pinned domain has its directory registered, when enabled.</summary>
            /// <param name="enabled">Whether auto registration is enabled.</param>
            /// <param name="claimType">An additional claim type.</param>
            /// <param name="claimValue">The additional claim value.</param>
            /// <param name="directory">The tid claim.</param>
            /// <param name="expectedStatus">The expected response status.</param>
            /// <returns>The test task.</returns>
            [Theory]
            [InlineData(true, "xms_edov", "true", Directory, StatusCodes.Status200OK)]
            [InlineData(true, "xms_edov", "1", Directory, StatusCodes.Status200OK)]
            [InlineData(false, "xms_edov", "true", Directory, StatusCodes.Status404NotFound)]
            [InlineData(true, "xms_edov", "false", Directory, StatusCodes.Status404NotFound)]
            [InlineData(true, "other", "true", Directory, StatusCodes.Status404NotFound)]
            [InlineData(true, "xms_edov", "true", "9188040d-6c67-4c5b-b112-36a304b66dad", StatusCodes.Status404NotFound)]
            public async Task AutoRegistersDirectoryAsync(bool enabled, string claimType, string claimValue, string directory, int expectedStatus)
            {
                await using var environment = new TenantResolutionTestEnvironment(
                    TenantLookupSource.EmailDomain,
                    LoggerFactory,
                    enabled ? services => _ = services.AddEntraDirectoryAutoRegistration() : null);
                await environment.SeedAsync(TenantLookupSource.EmailDomain, "example.com");
                var context = environment.CreateContext();
                context.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("email", "user@example.com"), new Claim("tid", directory), new Claim(claimType, claimValue) }, "test"));

                await environment.RunAsync(context, _ => Task.CompletedTask);

                Assert.Equal(expectedStatus, context.Response.StatusCode);
                await using var database = environment.Factory.CreateDbContext();
                Assert.Equal(expectedStatus == StatusCodes.Status200OK, database.Lookups.Any(x => x.Source == TenantLookupSource.EntraTenantId));
            }

            /// <summary>Guests do not register the directory which hosts them.</summary>
            /// <param name="claimType">The claim identifying a guest.</param>
            /// <param name="claimValue">The claim value.</param>
            /// <returns>The test task.</returns>
            [Theory]
            [InlineData("acct", "1")]
            [InlineData("idp", "live.com")]
            [InlineData("idp", "https://sts.windows.net/9232d548-f503-4635-a6bf-6c185db7e46f/")]
            [InlineData("http://schemas.microsoft.com/identity/claims/identityprovider", "google.com")]
            public async Task DoesNotAutoRegisterForGuestAsync(string claimType, string claimValue)
            {
                await using var environment = new TenantResolutionTestEnvironment(
                    TenantLookupSource.EmailDomain,
                    LoggerFactory,
                    services => _ = services.AddEntraDirectoryAutoRegistration());
                await environment.SeedAsync(TenantLookupSource.EmailDomain, "example.com");
                var context = environment.CreateContext();
                context.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("email", "user@example.com"), new Claim("tid", Directory), new Claim("xms_edov", "true"), new Claim(claimType, claimValue) }, "test"));

                await environment.RunAsync(context, _ => Task.CompletedTask);

                Assert.Equal(StatusCodes.Status404NotFound, context.Response.StatusCode);
            }

            /// <summary>An exact email address match does not register a directory unless the domain is pinned.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task DoesNotAutoRegisterUnpinnedDomainAsync()
            {
                await using var environment = new TenantResolutionTestEnvironment(
                    TenantLookupSource.Email,
                    LoggerFactory,
                    services => _ = services.AddEntraDirectoryAutoRegistration());
                await environment.SeedAsync(TenantLookupSource.Email, "user@example.com");
                var context = environment.CreateContext();
                context.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("email", "user@example.com"), new Claim("tid", Directory), new Claim("xms_edov", "true") }, "test"));

                await environment.RunAsync(context, _ => Task.CompletedTask);

                Assert.Equal(StatusCodes.Status404NotFound, context.Response.StatusCode);
            }

            /// <summary>Domains blocked after they were pinned stop working for resolution.</summary>
            /// <param name="source">The lookup source.</param>
            /// <returns>The test task.</returns>
            [Theory]
            [InlineData(TenantLookupSource.Email)]
            [InlineData(TenantLookupSource.EmailDomain)]
            public async Task RejectsBlockedDomainAsync(TenantLookupSource source)
            {
                await using var environment = new TenantResolutionTestEnvironment(source, LoggerFactory);
                await environment.SeedAsync(source, source == TenantLookupSource.Email ? "user@mail.example.com" : "mail.example.com");
                await using (var database = environment.Factory.CreateDbContext())
                {
                    _ = await database.BlockedEmailDomains.AddAsync(new BlockedEmailDomain { Domain = "example.com" }, TestContext.Current.CancellationToken);
                    _ = await database.SaveChangesAsync(TestContext.Current.CancellationToken);
                }

                var context = environment.CreateContext();
                context.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("email", "user@mail.example.com") }, "test"));

                await environment.RunAsync(context, _ => Task.CompletedTask);

                Assert.Equal(StatusCodes.Status404NotFound, context.Response.StatusCode);
            }

            /// <summary>Domain based membership also requires the user's directory to belong to the tenant.</summary>
            /// <param name="directory">The tid claim.</param>
            /// <param name="expectedStatus">The expected response status.</param>
            /// <returns>The test task.</returns>
            [Theory]
            [InlineData("e8d07018-b993-4415-a986-293492239457", StatusCodes.Status200OK)]
            [InlineData("9232d548-f503-4635-a6bf-6c185db7e46f", StatusCodes.Status403Forbidden)]
            public async Task ValidatesDomainMembershipAsync(string directory, int expectedStatus)
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.HostPrefix, LoggerFactory);
                await environment.SeedAsync(TenantLookupSource.HostPrefix, "customer");
                await environment.AddLookupAsync(TenantLookupSource.EmailDomain, "example.com");
                await environment.AddLookupAsync(TenantLookupSource.EntraTenantId, "e8d07018-b993-4415-a986-293492239457");
                var context = environment.CreateContext();
                context.Request.Host = new HostString("customer.example.com");
                context.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("email", "user@example.com"), new Claim("tid", directory) }, "test"));

                await environment.BuildMembershipPipeline(TenantLookupSource.EmailDomain, _ => Task.CompletedTask)(context);

                Assert.Equal(expectedStatus, context.Response.StatusCode);
            }

            /// <summary>Falls back to an email shaped preferred username from an Entra ID identity only.</summary>
            /// <param name="preferredUsername">The preferred_username claim.</param>
            /// <param name="email">The email claim, if any.</param>
            /// <param name="fromEntra">Whether the identity has an Entra tenant ID.</param>
            /// <param name="expectedStatus">The expected response status.</param>
            /// <returns>The test task.</returns>
            [Theory]
            [InlineData("user@example.com", null, true, StatusCodes.Status200OK)]
            [InlineData("other@example.com", "user@example.com", true, StatusCodes.Status200OK)]
            [InlineData("user@example.com", "other@example.com", true, StatusCodes.Status404NotFound)]
            [InlineData("user@example.com", null, false, StatusCodes.Status404NotFound)]
            public async Task ReadsPreferredUsernameAsync(string preferredUsername, string? email, bool fromEntra, int expectedStatus)
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.Email, LoggerFactory);
                await environment.SeedAsync(TenantLookupSource.Email, "user@example.com");
                await environment.AddLookupAsync(TenantLookupSource.EntraTenantId, "e8d07018-b993-4415-a986-293492239457");
                var identity = new ClaimsIdentity(new[] { new Claim("preferred_username", preferredUsername) }, "test");
                if (email != null)
                {
                    identity.AddClaim(new Claim("email", email));
                }

                if (fromEntra)
                {
                    identity.AddClaim(new Claim("tid", "e8d07018-b993-4415-a986-293492239457"));
                }

                var context = environment.CreateContext();
                context.User = new ClaimsPrincipal(identity);

                await environment.RunAsync(context, _ => Task.CompletedTask);

                Assert.Equal(expectedStatus, context.Response.StatusCode);
            }

            /// <summary>Untrusted or conflicting claims cannot select a tenant.</summary>
            /// <param name="authenticated">Whether the identity is authenticated.</param>
            /// <param name="conflicting">Whether the identity contains conflicting claims.</param>
            /// <returns>The test task.</returns>
            [Theory]
            [InlineData(false, false)]
            [InlineData(true, true)]
            public async Task RejectsClaimsAsync(bool authenticated, bool conflicting)
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.Email, LoggerFactory);
                await environment.SeedAsync(TenantLookupSource.Email, "user@example.com");
                var context = environment.CreateContext();
                var claims = conflicting
                    ? new[] { new Claim("email", "user@example.com"), new Claim(ClaimTypes.Email, "other@example.com") }
                    : new[] { new Claim("email", "user@example.com") };
                context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, authenticated ? "test" : null));
                var invoked = false;
                await environment.RunAsync(context, _ =>
                {
                    invoked = true;
                    return Task.CompletedTask;
                });
                Assert.False(invoked);
                Assert.Equal(StatusCodes.Status404NotFound, context.Response.StatusCode);
                Assert.Null(environment.CurrentTenant.Id);
            }

            /// <summary>Unknown and inactive tenants do not reach downstream middleware.</summary>
            /// <param name="isActive">Whether the existing tenant is active.</param>
            /// <param name="host">The requested host.</param>
            /// <returns>The test task.</returns>
            [Theory]
            [InlineData(false, "customer.example.com")]
            [InlineData(true, "unknown.example.com")]
            [InlineData(true, "customer.example.com.attacker.test")]
            [InlineData(true, "customer.evil.example.com")]
            [InlineData(true, "example.com")]
            public async Task RejectsUnknownOrInactiveTenantAsync(bool isActive, string host)
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.HostPrefix, LoggerFactory);
                await environment.SeedAsync(TenantLookupSource.HostPrefix, "customer", isActive);
                var context = environment.CreateContext();
                context.Request.Host = new HostString(host);
                context.Request.Headers["X-Forwarded-Host"] = "customer.example.com";
                var invoked = false;
                await environment.RunAsync(context, _ =>
                {
                    invoked = true;
                    return Task.CompletedTask;
                });
                Assert.False(invoked);
                Assert.Equal(StatusCodes.Status404NotFound, context.Response.StatusCode);
                Assert.Null(environment.CurrentTenant.Id);
            }

            /// <summary>Only trusted forwarded hosts are applied before tenant resolution.</summary>
            /// <param name="remoteAddress">The direct peer address.</param>
            /// <param name="isTrusted">Whether the direct peer is trusted.</param>
            /// <returns>The test task.</returns>
            [Theory]
            [InlineData("192.0.2.10", true)]
            [InlineData("192.0.2.11", false)]
            public async Task HonorsTrustedProxiesAsync(string remoteAddress, bool isTrusted)
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.HostPrefix, LoggerFactory);
                await environment.SeedAsync(TenantLookupSource.HostPrefix, "customer");
                var context = environment.CreateContext();
                context.Connection.RemoteIpAddress = IPAddress.Parse(remoteAddress);
                context.Request.Host = new HostString("internal.invalid");
                context.Request.Headers["X-Forwarded-Host"] = "customer.example.com";
                var options = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedHost };
                options.KnownProxies.Add(IPAddress.Parse("192.0.2.10"));
                int? resolved = null;
                var pipeline = environment.BuildPipeline(httpContext =>
                {
                    resolved = httpContext.RequestServices.GetRequiredService<CurrentTenant>().Id;
                    return Task.CompletedTask;
                });
                var forwarded = new ForwardedHeadersMiddleware(pipeline, LoggerFactory, Options.Create(options));
                await forwarded.Invoke(context);
                Assert.Equal(isTrusted ? TenantResolutionTestEnvironment.TenantId : null, resolved);
                Assert.Equal(isTrusted ? StatusCodes.Status200OK : StatusCodes.Status404NotFound, context.Response.StatusCode);
            }

            /// <summary>Tenant state is cleared even when downstream middleware fails.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task ClearsTenantWhenDownstreamThrowsAsync()
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.HostPrefix, LoggerFactory);
                await environment.SeedAsync(TenantLookupSource.HostPrefix, "customer");
                var context = environment.CreateContext();
                context.Request.Host = new HostString("customer.example.com");
                _ = await Assert.ThrowsAsync<InvalidOperationException>(() => environment.RunAsync(context, _ => throw new InvalidOperationException()));
                Assert.Null(environment.CurrentTenant.Id);
                Assert.Null(environment.CurrentTenant.Name);
            }

            /// <summary>Concurrent request scopes keep tenant state independent.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task RequestScopesAreIsolatedAsync()
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.HostPrefix, LoggerFactory);
                await environment.SeedAsync(TenantLookupSource.HostPrefix, "customer");
                await using var secondScope = environment.CreateScope();
                var first = environment.CreateContext();
                first.Request.Host = new HostString("customer.example.com");
                var second = new DefaultHttpContext { RequestServices = secondScope.ServiceProvider };
                second.Request.Host = new HostString("missing.example.com");
                var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var firstRequest = environment.RunAsync(first, async _ =>
                {
                    entered.SetResult();
#pragma warning disable VSTHRD003 // The test coordinates two independent request scopes.
                    await release.Task.WaitAsync(TestContext.Current.CancellationToken);
#pragma warning restore VSTHRD003
                    Assert.Equal(TenantResolutionTestEnvironment.TenantId, environment.CurrentTenant.Id);
                });
                await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
                try
                {
                    await environment.RunAsync(second, _ => Task.CompletedTask);
                    Assert.Null(secondScope.ServiceProvider.GetRequiredService<CurrentTenant>().Id);
                    Assert.Equal(StatusCodes.Status404NotFound, second.Response.StatusCode);
                    Assert.Equal(TenantResolutionTestEnvironment.TenantId, environment.CurrentTenant.Id);
                }
                finally
                {
                    release.SetResult();
                    await firstRequest;
                }

                Assert.Null(environment.CurrentTenant.Id);
            }

            /// <summary>Database errors propagate instead of being treated as an unresolved tenant.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task DatabaseErrorsPropagateAsync()
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.Email, LoggerFactory);
                var context = environment.CreateContext();
                context.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("email", "user@example.com") }, "test"));
                _ = await Assert.ThrowsAsync<SqliteException>(() => environment.RunAsync(context, _ => Task.CompletedTask));
            }

            /// <summary>Invalid Entra tenant identifiers are rejected before database access.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task InvalidEntraIdDoesNotResolveAsync()
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.EntraTenantId, LoggerFactory);
                var context = environment.CreateContext();
                context.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("tid", "not-a-guid") }, "test"));
                await environment.RunAsync(context, _ => Task.CompletedTask);
                Assert.Equal(StatusCodes.Status404NotFound, context.Response.StatusCode);
                Assert.Null(environment.CurrentTenant.Id);
            }
        }
    }
}
