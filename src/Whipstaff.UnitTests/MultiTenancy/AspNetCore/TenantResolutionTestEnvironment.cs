// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Whipstaff.MultiTenancy.AspNetCore;
using Xunit;

namespace Whipstaff.UnitTests.MultiTenancy.AspNetCore
{
    /// <summary>A request scope with standalone tenant resolution registered.</summary>
    internal sealed class TenantResolutionTestEnvironment : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly ServiceProvider _provider;
        private readonly AsyncServiceScope _scope;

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
            _ = services.AddStandaloneTenantResolution(options => options.UseSqlite(_connection), source, "example.com");
            configureServices?.Invoke(services);
            _provider = services.BuildServiceProvider();
            _scope = _provider.CreateAsyncScope();
            CurrentTenant = _scope.ServiceProvider.GetRequiredService<CurrentTenant>();
        }

        /// <summary>Gets the tenant ID used by seeded data.</summary>
        public static int TenantId { get; } = 1;

        /// <summary>Gets the lookup database factory.</summary>
        public TenantLookupDbContextFactory Factory { get; }

        /// <summary>Gets the current tenant for the primary request scope.</summary>
        public CurrentTenant CurrentTenant { get; }

        /// <summary>Creates a request in the primary scope.</summary>
        /// <returns>The request context.</returns>
        public DefaultHttpContext CreateContext()
        {
            return new DefaultHttpContext { RequestServices = _scope.ServiceProvider };
        }

        /// <summary>Creates an additional request scope.</summary>
        /// <returns>The scope.</returns>
        public AsyncServiceScope CreateScope()
        {
            return _provider.CreateAsyncScope();
        }

        /// <summary>Builds a pipeline with tenant resolution ahead of the terminal delegate.</summary>
        /// <param name="next">The terminal delegate.</param>
        /// <returns>The pipeline.</returns>
        public RequestDelegate BuildPipeline(RequestDelegate next)
        {
            var app = new ApplicationBuilder(_provider);
            _ = app.UseStandaloneTenantResolution();
            app.Run(next);
            return app.Build();
        }

        /// <summary>Builds a pipeline with tenant resolution and membership validation.</summary>
        /// <param name="membershipSource">The claim defining membership.</param>
        /// <param name="next">The terminal delegate.</param>
        /// <returns>The pipeline.</returns>
        public RequestDelegate BuildMembershipPipeline(TenantLookupSource membershipSource, RequestDelegate next)
        {
            var app = new ApplicationBuilder(_provider);
            _ = app.UseStandaloneTenantResolution();
            _ = app.UseStandaloneTenantMembershipValidation(membershipSource);
            app.Run(next);
            return app.Build();
        }

        /// <summary>Runs a request through the pipeline.</summary>
        /// <param name="context">The request context.</param>
        /// <param name="next">The terminal delegate.</param>
        /// <returns>The request task.</returns>
        public Task RunAsync(HttpContext context, RequestDelegate next)
        {
            return BuildPipeline(next)(context);
        }

        /// <summary>Adds a tenant and a lookup entry for it.</summary>
        /// <param name="source">The lookup source.</param>
        /// <param name="value">The lookup value.</param>
        /// <param name="isActive">Whether the tenant is active.</param>
        /// <returns>The seeding task.</returns>
        public async Task SeedAsync(TenantLookupSource source, string value, bool isActive = true)
        {
            await using var database = Factory.CreateDbContext();
            _ = await database.Tenants.AddAsync(new Tenant { Id = TenantId, Name = "Customer", IsActive = isActive }, TestContext.Current.CancellationToken);
            _ = await database.Lookups.AddAsync(new TenantLookup { Source = source, Value = TenantLookup.Normalize(source, value), TenantId = TenantId }, TestContext.Current.CancellationToken);
            _ = await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        /// <summary>Adds a further lookup entry for the seeded tenant.</summary>
        /// <param name="source">The lookup source.</param>
        /// <param name="value">The lookup value.</param>
        /// <returns>The seeding task.</returns>
        public async Task AddLookupAsync(TenantLookupSource source, string value)
        {
            await using var database = Factory.CreateDbContext();
            _ = await database.Lookups.AddAsync(new TenantLookup { Source = source, Value = TenantLookup.Normalize(source, value), TenantId = TenantId }, TestContext.Current.CancellationToken);
            _ = await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        /// <inheritdoc />
        public async ValueTask DisposeAsync()
        {
            await _scope.DisposeAsync();
            await _provider.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }
}
