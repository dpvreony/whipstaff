// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NetTestRegimentation.XUnit.Logging;
using Whipstaff.MultiTenancy;
using Whipstaff.MultiTenancy.AspNetCore;
using Whipstaff.MultiTenancy.Mediator;
using Xunit;

namespace Whipstaff.UnitTests.MultiTenancy.AspNetCore
{
    /// <summary>Unit Tests for the record attempt command.</summary>
    public static class RecordDomainVerificationAttemptCommandHandlerTests
    {
        /// <summary>Unit Tests for the Handle method.</summary>
        public sealed class HandleMethod : TestWithLoggingBase
        {
            /// <summary>
            /// Initializes a new instance of the <see cref="HandleMethod"/> class.
            /// </summary>
            /// <param name="output">XUnit test output helper instance.</param>
            public HandleMethod(ITestOutputHelper output)
                : base(output)
            {
            }

            /// <summary>Every attempt is logged, and a later failure keeps the last verified time.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task LogsEachAttemptAsync()
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.EmailDomain, LoggerFactory);
                await environment.SeedAsync(TenantLookupSource.EmailDomain, "example.com");
                await using var database = environment.Factory.CreateDbContext();
                var time = new OffsetTimeProvider();
                var queryHandler = new GetPendingDomainVerificationsQueryHandler(database, time);
                var commandHandler = new RecordDomainVerificationAttemptCommandHandler(database, time, Options.Create(new DomainVerificationOptions()));
                var ct = TestContext.Current.CancellationToken;
                var pending = Assert.Single(await queryHandler.Handle(new GetPendingDomainVerificationsQuery(), ct));
                Assert.True(await commandHandler.Handle(new RecordDomainVerificationAttemptCommand(pending.VerificationId, true), ct));
                time.Offset = TimeSpan.FromDays(2);
                Assert.True(await commandHandler.Handle(new RecordDomainVerificationAttemptCommand(pending.VerificationId, false, new string('x', 2000)), ct));

                await using var verify = environment.Factory.CreateDbContext();
                var verification = await verify.DomainVerifications.Include(x => x.Attempts).SingleAsync(ct);
                Assert.Equal(DomainVerificationStatus.Failed, verification.Status);
                Assert.True(verification.LastVerifiedUtc < verification.LastAttemptUtc);
                Assert.Equal(verification.LastAttemptUtc + TimeSpan.FromHours(1), verification.NextCheckDueUtc);
                Assert.Equal([true, false], verification.Attempts.OrderBy(x => x.Created).Select(x => x.Passed));
                Assert.Equal(1000, verification.Attempts.Max(x => x.Detail?.Length));
            }

            /// <summary>A result for a removed pin is rejected, and the record is removed.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task RejectsRemovedPinAsync()
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.EmailDomain, LoggerFactory);
                await environment.SeedAsync(TenantLookupSource.EmailDomain, "example.com");
                await using var database = environment.Factory.CreateDbContext();
                var time = new OffsetTimeProvider();
                var queryHandler = new GetPendingDomainVerificationsQueryHandler(database, time);
                var commandHandler = new RecordDomainVerificationAttemptCommandHandler(database, time, Options.Create(new DomainVerificationOptions()));
                var ct = TestContext.Current.CancellationToken;
                var pending = Assert.Single(await queryHandler.Handle(new GetPendingDomainVerificationsQuery(), ct));
                _ = database.Lookups.Remove(await database.Lookups.SingleAsync(x => x.Source == TenantLookupSource.EmailDomain, ct));
                _ = await database.SaveChangesAsync(ct);

                Assert.False(await commandHandler.Handle(new RecordDomainVerificationAttemptCommand(pending.VerificationId, true), ct));
                Assert.Empty(await database.DomainVerifications.ToListAsync(ct));
            }

            /// <summary>Moving a domain to another tenant starts verification again.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task RejectsResultForPreviousTenantAsync()
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.EmailDomain, LoggerFactory);
                await environment.SeedAsync(TenantLookupSource.EmailDomain, "example.com");
                await using var database = environment.Factory.CreateDbContext();
                var time = new OffsetTimeProvider();
                var queryHandler = new GetPendingDomainVerificationsQueryHandler(database, time);
                var commandHandler = new RecordDomainVerificationAttemptCommandHandler(database, time, Options.Create(new DomainVerificationOptions()));
                var ct = TestContext.Current.CancellationToken;
                var pending = Assert.Single(await queryHandler.Handle(new GetPendingDomainVerificationsQuery(), ct));
                _ = await commandHandler.Handle(new RecordDomainVerificationAttemptCommand(pending.VerificationId, true), ct);
                const int otherId = 2;
                _ = await database.Tenants.AddAsync(new Tenant { Id = otherId, Name = "Other", IsActive = true }, ct);
                (await database.Lookups.SingleAsync(x => x.Source == TenantLookupSource.EmailDomain, ct)).TenantId = otherId;
                _ = await database.SaveChangesAsync(ct);

                Assert.False(await commandHandler.Handle(new RecordDomainVerificationAttemptCommand(pending.VerificationId, true), ct));
                var replacement = Assert.Single(await queryHandler.Handle(new GetPendingDomainVerificationsQuery(), ct));
                Assert.Equal(otherId.ToString(CultureInfo.InvariantCulture), replacement.TenantId);
                Assert.True(replacement.IsOnboarding);
                Assert.NotEqual(pending.Token, replacement.Token);
            }

            /// <summary>Renaming a pinned domain replaces its record, and the database stamps the times.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task ReplacesRecordWhenDomainIsRenamedAsync()
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.EmailDomain, LoggerFactory);
                await environment.SeedAsync(TenantLookupSource.EmailDomain, "example.com");
                await using var database = environment.Factory.CreateDbContext();
                var ct = TestContext.Current.CancellationToken;
                var lookup = await database.Lookups.SingleAsync(x => x.Source == TenantLookupSource.EmailDomain, ct);
                var created = lookup.Created;

                lookup.Value = "example.org";
                _ = await database.SaveChangesAsync(ct);

                var verification = await database.DomainVerifications.SingleAsync(ct);
                Assert.Equal("example.org", verification.Domain);
                Assert.True(verification.Id > 0);
                Assert.NotEqual(default, verification.Created);
                Assert.Equal(created, lookup.Created);
                Assert.True(lookup.Modified > created);
            }
        }
    }
}
