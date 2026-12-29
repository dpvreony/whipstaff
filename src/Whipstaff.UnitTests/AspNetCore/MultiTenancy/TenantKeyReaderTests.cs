// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using NetTestRegimentation.XUnit.Logging;
using Whipstaff.MultiTenancy.Internal;
using Xunit;

namespace Whipstaff.UnitTests.Features.MultiTenancy
{
    /// <summary>Unit Tests for the tenant key reader.</summary>
    public static class TenantKeyReaderTests
    {
        /// <summary>Unit Tests for the Read method.</summary>
        public sealed class ReadMethod : TestWithLoggingBase
        {
            /// <summary>
            /// Initializes a new instance of the <see cref="ReadMethod"/> class.
            /// </summary>
            /// <param name="output">XUnit test output helper instance.</param>
            public ReadMethod(ITestOutputHelper output)
                : base(output)
            {
            }

            /// <summary>Only an email shaped preferred username from an Entra ID identity is used.</summary>
            /// <param name="preferredUsername">The preferred_username claim.</param>
            /// <param name="fromEntra">Whether the identity has an Entra tenant ID.</param>
            /// <param name="expected">The expected key.</param>
            [Theory]
            [InlineData("user@example.com", true, "user@example.com")]
            [InlineData("user@example.com", false, null)]
            [InlineData("+441234567890", true, null)]
            [InlineData("user@", true, null)]
            public void ReadsPreferredUsername(string preferredUsername, bool fromEntra, string? expected)
            {
                var identity = new ClaimsIdentity(new[] { new Claim("preferred_username", preferredUsername) }, "test");
                if (fromEntra)
                {
                    identity.AddClaim(new Claim("tid", "e8d07018-b993-4415-a986-293492239457"));
                }

                var context = new DefaultHttpContext { User = new ClaimsPrincipal(identity) };

                var result = TenantKeyReader.Read(context, false, false, null);

                Assert.Equal(expected, result);
            }
        }
    }
}
