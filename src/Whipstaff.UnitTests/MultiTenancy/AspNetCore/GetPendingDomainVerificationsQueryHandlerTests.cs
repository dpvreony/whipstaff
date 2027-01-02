// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Globalization;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using NetTestRegimentation.XUnit.Logging;
using Whipstaff.MultiTenancy;
using Whipstaff.MultiTenancy.AspNetCore;
using Whipstaff.MultiTenancy.Mediator;
using Xunit;

namespace Whipstaff.UnitTests.MultiTenancy.AspNetCore
{
    /// <summary>Unit Tests for the pending domain verification query.</summary>
    public static class GetPendingDomainVerificationsQueryHandlerTests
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

            /// <summary>A newly pinned domain is due onboarding, with a token.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task ReturnsNewPinAsOnboardingAsync()
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.EmailDomain, LoggerFactory);
                await environment.SeedAsync(TenantLookupSource.EmailDomain, "example.com");
                await using var database = environment.Factory.CreateDbContext();
                var time = new OffsetTimeProvider();
                var queryHandler = new GetPendingDomainVerificationsQueryHandler(database, time);
                var ct = TestContext.Current.CancellationToken;
                var pending = Assert.Single(await queryHandler.Handle(new GetPendingDomainVerificationsQuery(), ct));

                Assert.Equal("example.com", pending.Domain);
                Assert.Equal(TenantResolutionTestEnvironment.TenantId.ToString(CultureInfo.InvariantCulture), pending.TenantId);
                Assert.True(pending.IsOnboarding);
                Assert.Equal(32, pending.Token.Length);
            }

            /// <summary>A passed domain is due again after the recheck interval.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task ReturnsVerifiedDomainAfterRecheckIntervalAsync()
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

                Assert.Empty(await queryHandler.Handle(new GetPendingDomainVerificationsQuery(), ct));
                time.Offset = TimeSpan.FromDays(2);
                Assert.False(Assert.Single(await queryHandler.Handle(new GetPendingDomainVerificationsQuery(), ct)).IsOnboarding);
            }
        }
    }
}
