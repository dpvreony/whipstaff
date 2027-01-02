// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Threading.Tasks;
using Finbuckle.MultiTenant.Abstractions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Whipstaff.Finbuckle.AspNetCore.MultiTenancy;

namespace Whipstaff.UnitTests.Finbuckle.AspNetCore.MultiTenancy
{
    /// <summary>A request scope with Finbuckle tenant resolution registered.</summary>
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
            _ = services.AddLookupTenantResolution(options => options.UseSqlite(_connection), source, "example.com");
            configureServices?.Invoke(services);
            _provider = services.BuildServiceProvider();
            _scope = _provider.CreateAsyncScope();
            Resolver = _scope.ServiceProvider.GetRequiredService<ITenantResolver<TenantInfo>>();
        }

        /// <summary>Gets the lookup database factory.</summary>
        public TenantLookupDbContextFactory Factory { get; }

        /// <summary>Gets the request services.</summary>
        public IServiceProvider RequestServices => _scope.ServiceProvider;

        /// <summary>Gets the tenant resolver.</summary>
        public ITenantResolver<TenantInfo> Resolver { get; }

        /// <inheritdoc />
        public async ValueTask DisposeAsync()
        {
            await _scope.DisposeAsync();
            await _provider.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }
}
