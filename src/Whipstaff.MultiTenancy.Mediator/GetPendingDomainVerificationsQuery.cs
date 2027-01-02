// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using global::Mediator;

namespace Whipstaff.MultiTenancy.Mediator
{
    /// <summary>Gets the domains which are due a check, the longest overdue first.</summary>
    /// <param name="BatchSize">The maximum number to return.</param>
    public sealed record GetPendingDomainVerificationsQuery(int BatchSize = 100) : IQuery<IReadOnlyList<PendingDomainVerification>>;
}
