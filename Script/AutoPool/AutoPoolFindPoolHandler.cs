using System;
using System.Collections.Generic;
using UnityEngine;

namespace AutoPool_Tool
{
    /// <summary>
    /// Locates existing pool entries for prefab, Resources, and generic types,
    /// creating new entries when none exists.
    /// </summary>
    public class AutoPoolFindPoolHandler
    {
        MainAutoPool _autoPool;

        public AutoPoolFindPoolHandler(MainAutoPool autoPool)
        {
            _autoPool = autoPool;
        }

        /// <summary>
        /// Returns the pool entry for the given prefab, registering a new one if necessary.
        /// </summary>
        public PoolInfo FindPool(GameObject poolPrefab)
        {
            if (poolPrefab == null)
            {
                Debug.LogError("The pool prefab is null or has been destroyed.");
                return null;
            }

            int prefabID = poolPrefab.GetInstanceID();

            if (_autoPool.PoolDic.ContainsKey(prefabID) == false)
                _autoPool.RegisterPool(poolPrefab, prefabID);

            PoolInfo pool = _autoPool.PoolDic[prefabID];
            pool.IsUsed = true;
            pool.IsActive = true;
            return pool;
        }

        /// <summary>
        /// Returns the pool entry for the given Resources path, loading and registering
        /// the prefab on first access.
        /// </summary>
        public PoolInfo FindResourcesPool(string resources)
        {
            Dictionary<string, int> resourcePool = _autoPool.ResourcesPoolDic;

            if (resourcePool.ContainsKey(resources) == false)
            {
                GameObject prefab = Resources.Load<GameObject>(resources);
                if (prefab == null)
                {
                    Debug.LogError($"There's no resource in Resources that matches {resources}.");
                    return null;
                }

                int prefabID = prefab.GetInstanceID();
                // The prefab may already have a pool: used through ObjectPool, or loaded with
                // a path that only differs in letter case.
                if (_autoPool.PoolDic.ContainsKey(prefabID) == false)
                    _autoPool.RegisterPool(prefab, prefabID);
                resourcePool.Add(resources, prefabID);
            }

            PoolInfo pool = _autoPool.PoolDic[resourcePool[resources]];
            pool.IsUsed = true;
            pool.IsActive = true;
            return pool;
        }

        /// <summary>
        /// Returns the generic pool entry for type <typeparamref name="T"/>,
        /// registering a new one if necessary.
        /// </summary>
        public GenericPoolInfo FindGenericPool<T>() where T : class, IPoolGeneric, new()
        {
            if (_autoPool.GenericPoolDic.ContainsKey(typeof(T)) == false)
                _autoPool.RegisterGenericPool<T>();

            GenericPoolInfo genericPool = _autoPool.GenericPoolDic[typeof(T)];
            genericPool.IsUsed = true;
            genericPool.IsActive = true;
            return genericPool;
        }

        /// <summary>
        /// Returns true if the pool stack contains at least one non-null instance.
        /// Silently purges any null entries (destroyed objects) from the top of the stack.
        /// </summary>
        public bool FindObject(PoolInfo info)
        {
            if (info == null) return false;

            while (true)
            {
                if (info.Pool.Count <= 0)
                    return false;

                if (info.Pool.Peek() != null)
                    return true;

                info.Pool.Pop();
            }
        }

        /// <summary>
        /// Returns true if the generic pool stack contains at least one non-null instance.
        /// Silently purges null entries from the top of the stack.
        /// </summary>
        public bool FindGeneric<T>(GenericPoolInfo poolInfo) where T : class, IPoolGeneric, new()
        {
            if (poolInfo == null) return false;

            while (true)
            {
                if (poolInfo.Pool.Count <= 0)
                    return false;

                if (poolInfo.Pool.Peek() != null)
                    return true;

                poolInfo.Pool.Pop();
            }
        }
    }
}
