// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Linq;
using System.Threading.Tasks;
using Finbuckle.MultiTenant.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Whipstaff.MultiTenancy;
using Whipstaff.MultiTenancy.Internal;

namespace Whipstaff.Finbuckle.AspNetCore.MultiTenancy
{
    internal sealed class TenantMembershipMiddleware
    {
        private static readonly Action<ILogger, string, Exception?> NotMember = LoggerMessage.Define<string>(
            LogLevel.Warning, new EventId(3, nameof(NotMember)), "Access denied: the user does not belong to tenant {TenantId}.");

        private readonly RequestDelegate _next;
        private readonly TenantLookupSource _source;
        private readonly ILogger<TenantMembershipMiddleware> _logger;

        public TenantMembershipMiddleware(RequestDelegate next, ILogger<TenantMembershipMiddleware> logger, TenantLookupSource source)
        {
            _next = next;
            _logger = logger;
            _source = source;
        }

        public async Task InvokeAsync(HttpContext context, TenantLookupDbContext database, IMultiTenantContextAccessor<TenantInfo> accessor)
        {
            var tenantId = accessor.MultiTenantContext?.TenantInfo?.Id;
            if (tenantId != null && context.User.Identities.Any(identity => identity.IsAuthenticated))
            {
                var value = TenantKeyReader.Read(context, false, _source == TenantLookupSource.EntraTenantId, null);
                var key = value != null && _source == TenantLookupSource.EmailDomain ? EmailDomains.FromAddress(value) : value;
                var normalized = key == null ? null : TenantLookup.Normalize(_source, key);
                var isMember = normalized != null && await database.Lookups
                    .AnyAsync(x => x.Source == _source && x.Value == normalized && x.TenantId == tenantId, context.RequestAborted)
                    .ConfigureAwait(false);
                if (isMember && _source != TenantLookupSource.EntraTenantId)
                {
                    isMember = await database.IsEmailTrustedAsync(context, value!, tenantId, context.RequestAborted).ConfigureAwait(false);
                }

                if (!isMember)
                {
                    NotMember(_logger, tenantId, null);
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return;
                }
            }

            await _next(context).ConfigureAwait(false);
        }
    }
}
