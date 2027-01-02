// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using NetTestRegimentation.XUnit.Logging;
using Whipstaff.MultiTenancy;
using Xunit;

namespace Whipstaff.UnitTests.Features.MultiTenancy
{
    /// <summary>Unit Tests for email domain normalization.</summary>
    public static class EmailDomainsTests
    {
        /// <summary>Unit Tests for the Normalize method.</summary>
        public sealed class NormalizeMethod : TestWithLoggingBase
        {
            /// <summary>
            /// Initializes a new instance of the <see cref="NormalizeMethod"/> class.
            /// </summary>
            /// <param name="output">XUnit test output helper instance.</param>
            public NormalizeMethod(ITestOutputHelper output)
                : base(output)
            {
            }

            /// <summary>Equivalent spellings produce one key.</summary>
            /// <param name="domain">The input.</param>
            /// <param name="expected">The normalized domain.</param>
            [Theory]
            [InlineData(" @Example.COM. ", "example.com")]
            [InlineData("B\u00fccher.example", "xn--bcher-kva.example")]
            public void NormalizesDomain(string domain, string expected)
            {
                Assert.Equal(expected, EmailDomains.Normalize(domain));
            }

            /// <summary>Values which are not domain names are rejected.</summary>
            /// <param name="domain">The input.</param>
            [Theory]
            [InlineData("")]
            [InlineData("localhost")]
            [InlineData("user@example.com")]
            [InlineData("example..com")]
            [InlineData("exa mple.com")]
            public void RejectsInvalidDomain(string domain)
            {
                _ = Assert.ThrowsAny<ArgumentException>(() => EmailDomains.Normalize(domain));
            }
        }
    }
}
