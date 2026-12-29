// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using global::Mediator;

namespace Whipstaff.MultiTenancy.Mediator
{
    /// <summary>Records the result of a check. Returns false if the domain is no longer pinned by the tenant which was checked.</summary>
    /// <param name="VerificationId">The identifier from the pending query.</param>
    /// <param name="Passed">Whether the check passed.</param>
    /// <param name="Detail">Optional diagnostic text.</param>
    public sealed record RecordDomainVerificationAttemptCommand(Guid VerificationId, bool Passed, string? Detail = null) : ICommand<bool>;
}
