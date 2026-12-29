// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Whipstaff.MultiTenancy
{
    /// <summary>An email domain which no tenant may use, including its subdomains.</summary>
    public sealed class BlockedEmailDomain
    {
        /// <summary>Gets or sets the domain, as returned by <see cref="EmailDomains.Normalize"/>.</summary>
        public required string Domain { get; set; }
    }
}
