// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Linq;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace Whipstaff.MultiTenancy.Internal
{
    /// <summary>
    /// Reads and normalizes a tenant key from the request host or authenticated user claims.
    /// </summary>
    /// <remarks>Host-based keys must be a single DNS label preceding the configured host domain. Claim-based
    /// keys are read from the configured tenant ID or email claims; missing, conflicting, or invalid values are
    /// rejected. Where an Entra ID identity has no email claim, an email shaped <c>preferred_username</c> is used.</remarks>
    public static class TenantKeyReader
    {
        private static readonly string[] EntraTenantIdClaimTypes = ["tid", "http://schemas.microsoft.com/identity/claims/tenantid"];
        private static readonly string[] EmailClaimTypes = ["email", ClaimTypes.Email];
        private static readonly string[] IdentityProviderClaimTypes = ["idp", "http://schemas.microsoft.com/identity/claims/identityprovider"];

        // The directory which every personal Microsoft account signs in from.
        private static readonly Guid PersonalAccountDirectory = new("9188040d-6c67-4c5b-b112-36a304b66dad");

        /// <summary>
        /// Reads the tenant key from the request host or authenticated identity claims.
        /// </summary>
        /// <param name="context">The HTTP context containing the request host and authenticated user claims.</param>
        /// <param name="hostSource">Whether to read the tenant key from the request host.</param>
        /// <param name="entraSource">Whether to read the Microsoft Entra tenant ID rather than the email address.</param>
        /// <param name="hostDomain">The host domain suffix used to identify the tenant key.</param>
        /// <returns>The tenant key; otherwise, <c>null</c> when a unique valid value cannot be determined.</returns>
        public static string? Read(
            HttpContext context,
            bool hostSource,
            bool entraSource,
            string? hostDomain)
        {
            ArgumentNullException.ThrowIfNull(context);

            if (hostSource)
            {
                var host = context.Request.Host.Host;
                var suffix = "." + hostDomain;
                if (!host.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                var prefix = host.Substring(0, host.Length - suffix.Length);
                return prefix.Length == 0 || prefix.Contains('.', StringComparison.Ordinal) || Uri.CheckHostName(prefix) != UriHostNameType.Dns
                    ? null
                    : prefix;
            }

            var identities = context.User.Identities.Where(identity => identity.IsAuthenticated).ToArray();
            var values = ReadClaims(identities, entraSource ? EntraTenantIdClaimTypes : EmailClaimTypes);
            if (!entraSource && values.Length == 0)
            {
                // Other identity providers may let users choose preferred_username, so only trust it from Entra ID.
                var entraIdentities = identities.Where(identity => ReadClaims([identity], EntraTenantIdClaimTypes).Length > 0).ToArray();
                values = ReadClaims(entraIdentities, ["preferred_username"])
                    .Where(value => value.IndexOf('@', StringComparison.Ordinal) > 0 && value[^1] != '@')
                    .ToArray();
            }

            return values.Length != 1 || (entraSource && !Guid.TryParse(values[0], out _)) ? null : values[0];
        }

        /// <summary>Gets whether any authenticated identity carries a Microsoft Entra tenant ID claim.</summary>
        /// <param name="context">The HTTP context containing the authenticated user claims.</param>
        /// <returns>True if a tenant ID claim is present, even if it is invalid or conflicting.</returns>
        public static bool HasEntraTenantId(HttpContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            return ReadClaims(context.User.Identities.Where(identity => identity.IsAuthenticated).ToArray(), EntraTenantIdClaimTypes).Length > 0;
        }

        /// <summary>Gets whether the claims show that the user's Entra ID directory owns the domain of their email claim.</summary>
        /// <remarks>Requires a single authenticated identity for a work or school account which is a member of
        /// its directory, with the <c>xms_edov</c> optional claim set.</remarks>
        /// <param name="context">The HTTP context containing the authenticated user claims.</param>
        /// <param name="email">The email address, which must come from an email claim.</param>
        /// <returns>True if the directory can be trusted for the email domain.</returns>
        public static bool IsEmailDomainOwnerDirectory(HttpContext context, string email)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(email);

            var identities = context.User.Identities.Where(identity => identity.IsAuthenticated).ToArray();
            if (identities.Length != 1)
            {
                return false;
            }

            var directories = ReadClaims(identities, EntraTenantIdClaimTypes);
            if (directories.Length != 1 || !Guid.TryParse(directories[0], out var directory) || directory == PersonalAccountDirectory)
            {
                return false;
            }

            var emails = ReadClaims(identities, EmailClaimTypes);
            var verified = ReadClaims(identities, ["xms_edov"]);

            // xms_edov is also set for some guests, whose directory does not own the domain.
            var issuer = $"https://sts.windows.net/{directory:D}/";
            return emails.Length == 1
                && string.Equals(emails[0], email, StringComparison.OrdinalIgnoreCase)
                && verified.Length == 1
                && (verified[0] == "1" || string.Equals(verified[0], bool.TrueString, StringComparison.OrdinalIgnoreCase))
                && ReadClaims(identities, ["acct"]).All(value => value == "0")
                && ReadClaims(identities, IdentityProviderClaimTypes).All(value => string.Equals(value, issuer, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Normalizes a value according to the specified tenant source.
        /// </summary>
        /// <remarks>The value is trimmed before normalization. When entraSource is true, value must be a
        /// valid GUID.</remarks>
        /// <param name="value">The value to normalize.</param>
        /// <param name="hostSource">Whether the value originates from a host source.</param>
        /// <param name="entraSource">Whether the value originates from Microsoft Entra ID.</param>
        /// <returns>A normalized string. Entra ID values are returned as lowercase GUID strings in D format; host values are
        /// lowercased and all other values are uppercased.</returns>
        public static string Normalize(string value, bool hostSource, bool entraSource)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            value = value.Trim();
            if (entraSource)
            {
                return Guid.Parse(value).ToString("D");
            }

            return hostSource ? value.ToLowerInvariant() : value.ToUpperInvariant();
        }

        private static string[] ReadClaims(ClaimsIdentity[] identities, string[] claimTypes)
        {
            return identities
                .SelectMany(identity => identity.Claims)
                .Where(claim => claimTypes.Contains(claim.Type, StringComparer.Ordinal) && !string.IsNullOrWhiteSpace(claim.Value))
                .Select(claim => claim.Value.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(2)
                .ToArray();
        }
    }
}
