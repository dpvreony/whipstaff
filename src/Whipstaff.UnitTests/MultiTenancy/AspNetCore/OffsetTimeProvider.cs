// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;

namespace Whipstaff.UnitTests.MultiTenancy.AspNetCore
{
    /// <summary>A clock which can be moved forward.</summary>
    internal sealed class OffsetTimeProvider : TimeProvider
    {
        /// <summary>Gets or sets how far ahead of the system clock this is.</summary>
        public TimeSpan Offset { get; set; }

        /// <inheritdoc />
        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Offset;
    }
}
