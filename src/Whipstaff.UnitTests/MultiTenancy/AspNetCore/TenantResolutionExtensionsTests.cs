// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using Microsoft.Extensions.DependencyInjection;
using NetTestRegimentation.XUnit.Logging;
using Whipstaff.MultiTenancy.AspNetCore;
using Xunit;

namespace Whipstaff.UnitTests.MultiTenancy.AspNetCore
{
    /// <summary>Unit Tests for the standalone tenant resolution extensions.</summary>
    public static class TenantResolutionExtensionsTests
    {
        /// <summary>Unit Tests for the AddStandaloneTenantResolution method.</summary>
        public sealed class AddStandaloneTenantResolutionMethod : TestWithLoggingBase
        {
            /// <summary>
            /// Initializes a new instance of the <see cref="AddStandaloneTenantResolutionMethod"/> class.
            /// </summary>
            /// <param name="output">XUnit test output helper instance.</param>
            public AddStandaloneTenantResolutionMethod(ITestOutputHelper output)
                : base(output)
            {
            }

            /// <summary>Rejects invalid source and host configuration.</summary>
            /// <param name="source">The lookup source.</param>
            /// <param name="hostDomain">The configured parent domain.</param>
            [Theory]
            [InlineData(TenantLookupSource.None, null)]
            [InlineData(TenantLookupSource.HostPrefix, null)]
            [InlineData(TenantLookupSource.HostPrefix, "bad host")]
            public void RejectsInvalidConfiguration(TenantLookupSource source, string? hostDomain)
            {
                var services = new ServiceCollection();
                _ = Assert.ThrowsAny<ArgumentException>(() => services.AddStandaloneTenantResolution(_ => { }, source, hostDomain));
            }
        }
    }
}
