// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using Volo.Abp.MultiTenancy;
using Whipstaff.EntityFramework.MultiTenancy.SingleDatabase;

namespace Whipstaff.Abp.AspNetCore.MultiTenancy
{
    internal sealed class AbpTenantIdentifierProvider : ITenantIdentifierProvider<Guid>
    {
        private readonly ICurrentTenant _currentTenant;

        public AbpTenantIdentifierProvider(ICurrentTenant currentTenant)
        {
            _currentTenant = currentTenant;
        }

        public Guid TenantId => _currentTenant.Id ?? throw new InvalidOperationException("No tenant has been resolved.");
    }
}
