// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using Finbuckle.MultiTenant.Abstractions;
using Whipstaff.EntityFramework.MultiTenancy.SingleDatabase;

namespace Whipstaff.Finbuckle.AspNetCore.MultiTenancy
{
    internal sealed class FinbuckleTenantIdentifierProvider : ITenantIdentifierProvider<Guid>
    {
        private readonly IMultiTenantContextAccessor<TenantInfo> _accessor;

        public FinbuckleTenantIdentifierProvider(IMultiTenantContextAccessor<TenantInfo> accessor)
        {
            _accessor = accessor;
        }

        public Guid TenantId => Guid.TryParse(_accessor.MultiTenantContext.TenantInfo?.Id, out var id)
            ? id
            : throw new InvalidOperationException("No tenant with a GUID ID has been resolved.");
    }
}
