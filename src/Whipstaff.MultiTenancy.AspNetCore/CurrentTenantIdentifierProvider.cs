// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using Whipstaff.EntityFramework.MultiTenancy.SingleDatabase;

namespace Whipstaff.MultiTenancy.AspNetCore
{
    internal sealed class CurrentTenantIdentifierProvider : ITenantIdentifierProvider<Guid>
    {
        private readonly CurrentTenant _currentTenant;

        public CurrentTenantIdentifierProvider(CurrentTenant currentTenant)
        {
            _currentTenant = currentTenant;
        }

        public Guid TenantId => _currentTenant.Id ?? throw new InvalidOperationException("No tenant has been resolved.");
    }
}
