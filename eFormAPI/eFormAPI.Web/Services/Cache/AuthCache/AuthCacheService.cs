// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace eFormAPI.Web.Services.Cache.AuthCache;

using System;
using Infrastructure.Models.Auth;
using Microsoft.Extensions.Caching.Memory;

public sealed class AuthCacheService : IAuthCacheService
{
    /// <summary>
    /// The cache expiration
    /// </summary>
    private const int CacheExpiration = 24; // Cache Sliding Expiration in hours

    /// <summary>
    /// The key string
    /// </summary>
    private const string KeyString = "Auth";

    /// <summary>
    /// The cache
    /// </summary>
    private readonly IMemoryCache _cache;

    /// <summary>
    /// Initializes a new instance of the <see cref="AuthCacheService" /> class.
    /// </summary>
    /// <param name="memoryCache">The memory cache.</param>
    public AuthCacheService(IMemoryCache memoryCache)
    {
        _cache = memoryCache;
    }

    public AuthItem TryGetValue(int userId)
    {
        var cacheKey = $"{KeyString}:{userId}";

        // Look for cache key.
        if (!_cache.TryGetValue(cacheKey, out AuthItem cacheEntry))
        {
            return null;
        }

        return cacheEntry;
    }

    public void Set(AuthItem authItem, int userId)
    {
        var cacheKey = $"{KeyString}:{userId}";

        // Set cache options.
        var cacheEntryOptions = new MemoryCacheEntryOptions()
            .SetSlidingExpiration(TimeSpan.FromHours(CacheExpiration));

        // Save data in cache.
        _cache.Set(cacheKey, authItem, cacheEntryOptions);
    }

    public void Remove(int userId)
    {
        _cache.Remove($"{KeyString}:{userId}");
    }
}