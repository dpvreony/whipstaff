// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using NetTestRegimentation.XUnit.Logging;
using Volo.Abp;
using Volo.Abp.MultiTenancy;
using Volo.Abp.MultiTenancy.ConfigurationStore;
using Volo.Abp.MultiTenancy.Localization;
using Whipstaff.Abp.AspNetCore.MultiTenancy;
using Whipstaff.EntityFramework.MultiTenancy.SingleDatabase;
using Xunit;

namespace Whipstaff.UnitTests.Abp.AspNetCore.MultiTenancy
{
    /// <summary>Unit Tests for the ABP tenant resolution extensions.</summary>
    public static class TenantResolutionExtensionsTests
    {
        /// <summary>Unit Tests for the AddAbpLookupTenantResolution method.</summary>
        public sealed class AddAbpLookupTenantResolutionMethod : TestWithLoggingBase
        {
            /// <summary>
            /// Initializes a new instance of the <see cref="AddAbpLookupTenantResolutionMethod"/> class.
            /// </summary>
            /// <param name="output">XUnit test output helper instance.</param>
            public AddAbpLookupTenantResolutionMethod(ITestOutputHelper output)
                : base(output)
            {
            }

            /// <summary>The tenant guard receives ABP's current tenant.</summary>
            [Fact]
            public void SuppliesCurrentTenantToIsolation()
            {
                var services = new ServiceCollection();
                _ = services.AddSingleton(LoggerFactory);
                _ = services.AddLogging();
                _ = services.AddSingleton<ICurrentTenant>(new CurrentTenant(AsyncLocalCurrentTenantAccessor.Instance));
                _ = services.AddAbpLookupTenantResolution(_ => { }, TenantLookupSource.Email);
                using var provider = services.BuildServiceProvider();
                using var scope = provider.CreateScope();
                var identifier = scope.ServiceProvider.GetRequiredService<ITenantIdentifierProvider<Guid>>();
                _ = Assert.Throws<InvalidOperationException>(() => identifier.TenantId);

                var tenantId = Guid.NewGuid();
                using var change = scope.ServiceProvider.GetRequiredService<ICurrentTenant>().Change(tenantId);

                Assert.Equal(tenantId, identifier.TenantId);
                Assert.NotNull(scope.ServiceProvider.GetRequiredService<TenantGuardSaveChangesInterceptor<Guid>>());
            }

            /// <summary>Resolves each supported source to an ABP tenant ID.</summary>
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
                await environment.SeedAsync(source, storedValue);
                if (source == TenantLookupSource.HostPrefix)
                {
                    environment.HttpContext.Request.Host = new HostString(requestValue, 443);
                }
                else
                {
                    environment.HttpContext.User = TenantResolutionTestEnvironment.Principal(new Claim(claimType, requestValue));
                }

                var result = await environment.Resolver.ResolveTenantIdOrNameAsync();
                Assert.Equal(TenantResolutionTestEnvironment.TenantId.ToString("D"), result.TenantIdOrName);
                Assert.Equal("WhipstaffLookup", Assert.Single(result.AppliedResolvers));
            }

            /// <summary>ABP validates that the resolved tenant exists and is active in its tenant store.</summary>
            /// <param name="exists">Whether the ABP tenant exists.</param>
            /// <param name="active">Whether the ABP tenant is active.</param>
            /// <param name="expectedError">The expected ABP error code, if any.</param>
            /// <returns>The test task.</returns>
            [Theory]
            [InlineData(true, true, null)]
            [InlineData(false, false, "Volo.AbpIo.MultiTenancy:010001")]
            [InlineData(true, false, "Volo.AbpIo.MultiTenancy:010002")]
            public async Task AbpStoreValidatesResolvedTenantAsync(bool exists, bool active, string? expectedError)
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.Email, LoggerFactory);
                await environment.SeedAsync(TenantLookupSource.Email, "user@example.com");
                environment.HttpContext.User = TenantResolutionTestEnvironment.Principal(new Claim("email", "user@example.com"));
                var tenantId = TenantResolutionTestEnvironment.TenantId;
                var services = new ServiceCollection();
                _ = services.AddSingleton(LoggerFactory);
                _ = services.AddLogging();
                _ = services.AddLocalization();
                _ = services.Configure<AbpDefaultTenantStoreOptions>(options =>
                {
                    options.Tenants = exists
                        ? new[] { new TenantConfiguration(tenantId, "tenant") { IsActive = active } }
                        : Array.Empty<TenantConfiguration>();
                });
                await using var provider = services.BuildServiceProvider();
                var configurationProvider = new TenantConfigurationProvider(
                    environment.Resolver,
                    new DefaultTenantStore(provider.GetRequiredService<IOptionsMonitor<AbpDefaultTenantStoreOptions>>()),
                    new NullTenantResolveResultAccessor(),
                    provider.GetRequiredService<IStringLocalizer<AbpMultiTenancyResource>>(),
                    new UpperInvariantTenantNormalizer());
                if (expectedError == null)
                {
                    Assert.Equal(tenantId, (await configurationProvider.GetAsync())?.Id);
                }
                else
                {
                    var exception = await Assert.ThrowsAsync<BusinessException>(() => configurationProvider.GetAsync());
                    Assert.Equal(expectedError, exception.Code);
                }
            }
        }
    }
}
