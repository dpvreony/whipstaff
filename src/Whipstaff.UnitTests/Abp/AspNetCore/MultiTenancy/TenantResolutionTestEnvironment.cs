// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volo.Abp.AspNetCore.Security.Claims;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Security.Claims;
using Volo.Abp.Users;
using Whipstaff.Abp.AspNetCore.MultiTenancy;
using Xunit;

namespace Whipstaff.UnitTests.Abp.AspNetCore.MultiTenancy
{
    /// <summary>A request with ABP lookup tenant resolution registered.</summary>
    internal sealed class TenantResolutionTestEnvironment : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly ServiceProvider _provider;
        private readonly IHttpContextAccessor _accessor;

        /// <summary>
        /// Initializes a new instance of the <see cref="TenantResolutionTestEnvironment"/> class.
        /// </summary>
        /// <param name="source">The lookup source.</param>
        /// <param name="loggerFactory">The logger factory.</param>
        /// <param name="configureServices">Registers additional services.</param>
        public TenantResolutionTestEnvironment(TenantLookupSource source, ILoggerFactory loggerFactory, Action<IServiceCollection>? configureServices = null)
        {
            _connection = new SqliteConnection("Data Source=:memory:");
            _connection.Open();
            Factory = new TenantLookupDbContextFactory(_connection, loggerFactory);
            var services = new ServiceCollection();
            _ = services.AddSingleton(loggerFactory);
            _ = services.AddLogging();
            _ = services.AddAbpLookupTenantResolution(options => options.UseSqlite(_connection), source, "example.com");
            _ = services.Configure<AbpTenantResolveOptions>(options =>
            {
                options.TenantResolvers.Add(new CurrentUserTenantResolveContributor());
                options.FallbackTenant = "unsafe-fallback";
            });
            _ = services.AddTransient<ICurrentUser, CurrentUser>();
            _ = services.AddTransient<ICurrentPrincipalAccessor, HttpContextCurrentPrincipalAccessor>();
            configureServices?.Invoke(services);
            _provider = services.BuildServiceProvider();
            _accessor = _provider.GetRequiredService<IHttpContextAccessor>();
            HttpContext = new DefaultHttpContext { RequestServices = _provider };
            _accessor.HttpContext = HttpContext;
            Resolver = new TenantResolver(_provider.GetRequiredService<IOptions<AbpTenantResolveOptions>>(), _provider);
        }

        /// <summary>Gets the tenant ID used by seeded lookups.</summary>
        public static Guid TenantId { get; } = Guid.Parse("e43f729c-dc7b-4e84-9fd8-682b3d01d93e");

        /// <summary>Gets the lookup database factory.</summary>
        public TenantLookupDbContextFactory Factory { get; }

        /// <summary>Gets the current request.</summary>
        public DefaultHttpContext HttpContext { get; }

        /// <summary>Gets the tenant resolver.</summary>
        public TenantResolver Resolver { get; }

        /// <summary>Creates an authenticated principal.</summary>
        /// <param name="claims">The identity claims.</param>
        /// <returns>The principal.</returns>
        public static ClaimsPrincipal Principal(params Claim[] claims)
        {
            return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        }

        /// <summary>Adds a lookup entry.</summary>
        /// <param name="source">The lookup source.</param>
        /// <param name="value">The lookup value.</param>
        /// <returns>The seeding task.</returns>
        public async Task SeedAsync(TenantLookupSource source, string value)
        {
            await using var database = Factory.CreateDbContext();
            _ = await database.Lookups.AddAsync(
                new TenantLookup { Source = source, Value = TenantLookup.Normalize(source, value), TenantId = TenantId },
                TestContext.Current.CancellationToken).ConfigureAwait(false);
            _ = await database.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async ValueTask DisposeAsync()
        {
            _accessor.HttpContext = null;
            await _provider.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }
}
