// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Net;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using NetTestRegimentation.XUnit.Logging;
using Volo.Abp.Security.Claims;
using Whipstaff.Abp.AspNetCore.MultiTenancy;
using Whipstaff.MultiTenancy;
using Xunit;

namespace Whipstaff.UnitTests.Abp.AspNetCore.MultiTenancy
{
    /// <summary>Unit Tests for the ABP lookup tenant resolve contributor.</summary>
    public static class LookupTenantResolveContributorTests
    {
        /// <summary>Unit Tests for the ResolveAsync method.</summary>
        public sealed class ResolveAsyncMethod : TestWithLoggingBase
        {
            private static readonly Guid UserId = Guid.Parse("a63d9860-dc0d-46b4-bba3-8671446a5bd7");

            /// <summary>
            /// Initializes a new instance of the <see cref="ResolveAsyncMethod"/> class.
            /// </summary>
            /// <param name="output">XUnit test output helper instance.</param>
            public ResolveAsyncMethod(ITestOutputHelper output)
                : base(output)
            {
            }

            /// <summary>Ignores untrusted and conflicting identity claims.</summary>
            /// <param name="authenticated">Whether the identity is authenticated.</param>
            /// <param name="conflicting">Whether the identity contains conflicting claims.</param>
            /// <returns>The test task.</returns>
            [Theory]
            [InlineData(false, false)]
            [InlineData(true, true)]
            public async Task RejectsUntrustedOrConflictingClaimsAsync(bool authenticated, bool conflicting)
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.Email, LoggerFactory);
                await environment.SeedAsync(TenantLookupSource.Email, "user@example.com");
                var claims = conflicting
                    ? new[] { new Claim("email", "user@example.com"), new Claim(ClaimTypes.Email, "other@example.com") }
                    : new[] { new Claim("email", "user@example.com") };
                environment.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(claims, authenticated ? "test" : null));
                var result = await environment.Resolver.ResolveTenantIdOrNameAsync();
                Assert.Null(result.TenantIdOrName);
            }

            /// <summary>Email domains only resolve when the user's directory also belongs to the tenant.</summary>
            /// <param name="directory">The tid claim.</param>
            /// <param name="resolves">Whether the tenant resolves.</param>
            /// <returns>The test task.</returns>
            [Theory]
            [InlineData("e8d07018-b993-4415-a986-293492239457", true)]
            [InlineData("9232d548-f503-4635-a6bf-6c185db7e46f", false)]
            public async Task ResolvesPinnedEmailDomainAsync(string directory, bool resolves)
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.EmailDomain, LoggerFactory);
                await environment.SeedAsync(TenantLookupSource.EmailDomain, "example.com");
                await environment.SeedAsync(TenantLookupSource.EntraTenantId, "e8d07018-b993-4415-a986-293492239457");
                environment.HttpContext.User = TenantResolutionTestEnvironment.Principal(new Claim("email", "user@Example.com"), new Claim("tid", directory));

                var result = await environment.Resolver.ResolveTenantIdOrNameAsync();

                Assert.Equal(resolves ? TenantResolutionTestEnvironment.TenantId.ToString("D") : null, result.TenantIdOrName);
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
                await environment.SeedAsync(TenantLookupSource.EmailDomain, "example.com");
                environment.HttpContext.User = TenantResolutionTestEnvironment.Principal(
                    new Claim("email", "user@example.com"),
                    new Claim("tid", "e8d07018-b993-4415-a986-293492239457"),
                    new Claim("xms_edov", "true"));

                var result = await environment.Resolver.ResolveTenantIdOrNameAsync();

                Assert.Equal(TenantResolutionTestEnvironment.TenantId.ToString("D"), result.TenantIdOrName);
            }

            /// <summary>Existing ABP tenant claims have priority over external lookup keys.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task ExistingAbpTenantTakesPriorityAsync()
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.Email, LoggerFactory);
                await environment.SeedAsync(TenantLookupSource.Email, "user@example.com");
                var existing = Guid.Parse("9232d548-f503-4635-a6bf-6c185db7e46f");
                environment.HttpContext.User = TenantResolutionTestEnvironment.Principal(
                    new Claim(AbpClaimTypes.UserId, UserId.ToString("D")),
                    new Claim(AbpClaimTypes.TenantId, existing.ToString("D")),
                    new Claim("email", "user@example.com"));
                var result = await environment.Resolver.ResolveTenantIdOrNameAsync();
                Assert.Equal(existing.ToString("D"), result.TenantIdOrName);
            }

            /// <summary>An authenticated ABP user without a tenant can be mapped by the selected identity key.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task AuthenticatedHostUserCanUseIdentityLookupAsync()
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.Email, LoggerFactory);
                await environment.SeedAsync(TenantLookupSource.Email, "user@example.com");
                environment.HttpContext.User = TenantResolutionTestEnvironment.Principal(
                    new Claim(AbpClaimTypes.UserId, UserId.ToString("D")),
                    new Claim("email", "user@example.com"));
                var result = await environment.Resolver.ResolveTenantIdOrNameAsync();
                Assert.Equal(TenantResolutionTestEnvironment.TenantId.ToString("D"), result.TenantIdOrName);
            }

            /// <summary>Missing lookup tables propagate database failures rather than resolving the host.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task DatabaseErrorsPropagateAsync()
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.Email, LoggerFactory);
                environment.HttpContext.User = TenantResolutionTestEnvironment.Principal(new Claim("email", "user@example.com"));
                _ = await Assert.ThrowsAsync<SqliteException>(() => environment.Resolver.ResolveTenantIdOrNameAsync());
            }

            /// <summary>An authenticated ABP host user cannot be switched to a tenant by a host header.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task AuthenticatedHostUserRemainsHostAsync()
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.HostPrefix, LoggerFactory);
                await environment.SeedAsync(TenantLookupSource.HostPrefix, "customer");
                environment.HttpContext.User = TenantResolutionTestEnvironment.Principal(new Claim(AbpClaimTypes.UserId, UserId.ToString("D")));
                environment.HttpContext.Request.Host = new HostString("customer.example.com");
                var result = await environment.Resolver.ResolveTenantIdOrNameAsync();
                Assert.Null(result.TenantIdOrName);
            }

            /// <summary>Only a trusted proxy's forwarded host is used by the resolver.</summary>
            /// <param name="remoteAddress">The direct peer address.</param>
            /// <param name="isTrusted">Whether the peer is trusted.</param>
            /// <returns>The test task.</returns>
            [Theory]
            [InlineData("192.0.2.10", true)]
            [InlineData("192.0.2.11", false)]
            public async Task ForwardedHostRequiresTrustedProxyAsync(string remoteAddress, bool isTrusted)
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.HostPrefix, LoggerFactory);
                await environment.SeedAsync(TenantLookupSource.HostPrefix, "customer");
                var context = environment.HttpContext;
                context.Connection.RemoteIpAddress = IPAddress.Parse(remoteAddress);
                context.Request.Host = new HostString("internal.invalid");
                context.Request.Headers["X-Forwarded-Host"] = "customer.example.com";
                var options = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedHost };
                options.KnownProxies.Add(IPAddress.Parse("192.0.2.10"));
                string? resolved = null;
                var middleware = new ForwardedHeadersMiddleware(
                    async _ => resolved = (await environment.Resolver.ResolveTenantIdOrNameAsync()).TenantIdOrName,
                    LoggerFactory,
                    Options.Create(options));
                await middleware.Invoke(context);
                Assert.Equal(isTrusted ? TenantResolutionTestEnvironment.TenantId.ToString("D") : null, resolved);
            }

            /// <summary>Rejects hosts outside the configured domain.</summary>
            /// <param name="host">The incoming host.</param>
            /// <returns>The test task.</returns>
            [Theory]
            [InlineData("customer.evil.example.com")]
            [InlineData("customer.example.com.attacker.test")]
            [InlineData("example.com")]
            public async Task RejectsUntrustedHostsAsync(string host)
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.HostPrefix, LoggerFactory);
                await environment.SeedAsync(TenantLookupSource.HostPrefix, "customer");
                environment.HttpContext.Request.Host = new HostString(host);
                environment.HttpContext.Request.Headers["X-Forwarded-Host"] = "customer.example.com";
                var result = await environment.Resolver.ResolveTenantIdOrNameAsync();
                Assert.Null(result.TenantIdOrName);
            }
        }
    }
}
