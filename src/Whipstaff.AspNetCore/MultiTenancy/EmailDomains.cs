// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Whipstaff.MultiTenancy
{
    /// <summary>Normalizes email domains for tenant pinning and blocking.</summary>
    public static class EmailDomains
    {
        /// <summary>Gets the public email domains which lookup databases block by default.</summary>
        public static IReadOnlyList<string> DefaultBlocked { get; } =
        [
            "aol.com",
            "gmail.com",
            "gmx.com",
            "googlemail.com",
            "hotmail.co.uk",
            "hotmail.com",
            "icloud.com",
            "live.co.uk",
            "live.com",
            "mac.com",
            "mail.com",
            "me.com",
            "msn.com",
            "outlook.com",
            "proton.me",
            "protonmail.com",
            "yahoo.co.uk",
            "yahoo.com",
            "yandex.com",
        ];

        /// <summary>Normalizes a domain to its lower case ASCII form.</summary>
        /// <param name="domain">The domain, optionally prefixed with <c>@</c>.</param>
        /// <returns>The normalized domain.</returns>
        /// <exception cref="ArgumentException">The value is not a domain name.</exception>
        public static string Normalize(string domain)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(domain);
            var trimmed = domain.Trim().TrimStart('@').TrimEnd('.');

            // IdnMapping throws ArgumentException for malformed labels.
            var ascii = new IdnMapping().GetAscii(trimmed).ToLowerInvariant();
            return ascii.Contains('.', StringComparison.Ordinal) && Uri.CheckHostName(ascii) == UriHostNameType.Dns
                ? ascii
                : throw new ArgumentException("A valid email domain is required.", nameof(domain));
        }

        /// <summary>Gets the normalized domain of an email address.</summary>
        /// <param name="email">The email address.</param>
        /// <returns>The domain, or <c>null</c> if the value is not an email address.</returns>
        public static string? FromAddress(string email)
        {
            ArgumentNullException.ThrowIfNull(email);
            var at = email.LastIndexOf('@', StringComparison.Ordinal);
            if (at <= 0)
            {
                return null;
            }

            try
            {
                return Normalize(email[(at + 1)..]);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        /// <summary>Gets a domain and its parents, so that blocking a domain also blocks its subdomains.</summary>
        /// <param name="domain">A normalized domain.</param>
        /// <returns>The domain and each parent which has at least two labels.</returns>
        public static string[] WithParents(string domain)
        {
            ArgumentNullException.ThrowIfNull(domain);
            var labels = domain.Split('.');
            var result = new string[Math.Max(1, labels.Length - 1)];
            for (var i = 0; i < result.Length; i++)
            {
                result[i] = string.Join('.', labels, i, labels.Length - i);
            }

            return result;
        }

        /// <summary>Gets the seed rows. Negative IDs cannot collide with generated ones.</summary>
        /// <returns>The rows for <see cref="DefaultBlocked"/>.</returns>
        public static BlockedEmailDomain[] DefaultBlockedSeed()
        {
            var seeded = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
            return DefaultBlocked
                .Select((domain, index) => new BlockedEmailDomain { Id = -(index + 1), Domain = domain, Created = seeded, Modified = seeded })
                .ToArray();
        }
    }
}
