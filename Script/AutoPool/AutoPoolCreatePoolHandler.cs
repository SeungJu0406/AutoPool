using System;
using System.Collections.Generic;
using UnityEngine;

namespace AutoPool_Tool
{
    /// <summary>
    /// Creates and registers new GameObject and generic pool entries.
    /// </summary>
    public class AutoPoolCreatePoolHandler
    {
        MainAutoPool _autoPool;

        public AutoPoolCreatePoolHandler(MainAutoPool autoPool)
        {
            _autoPool = autoPool;
        }

        /// <summary>
        /// Creates a child GameObject to serve as the pool's parent transform,
        /// initialises an empty stack, and registers the entry in PoolDic.
        /// </summary>
        public PoolInfo RegisterPool(GameObject poolPrefab, int prefabID)
        {
            Transform newParent = new GameObject(poolPrefab.name).transform;
            newParent.SetParent(_autoPool.transform, true);

            Stack<GameObject> newPool = new Stack<GameObject>();

            PoolInfo newPoolInfo = GetPoolInfo(newPool, poolPrefab, newParent);
            _autoPool.PoolDic.Add(prefabID, newPoolInfo);

            return newPoolInfo;
        }

        /// <summary>
        /// Creates an empty generic pool stack for type <typeparamref name="T"/>
        /// and registers the entry in GenericPoolDic.
        /// </summary>
        public GenericPoolInfo RegisterGenericPool<T>() where T : class, IPoolGeneric, new()
        {
            Stack<IPoolGeneric> newPool = new Stack<IPoolGeneric>();
            GenericPoolInfo genericPoolInfo = GetGenericPoolInfo<T>(newPool);

            _autoPool.GenericPoolDic.Add(typeof(T), genericPoolInfo);

            return genericPoolInfo;
        }

        /// <summary>
        /// Adds (or retrieves) a PooledObject component on the instance,
        /// links it to the pool, and subscribes the dormant-destroy event.
        /// </summary>
        public PooledObject AddPoolObjectComponent(GameObject instance, PoolInfo info)
        {
            PooledObject poolObject = instance.GetOrAddComponent<PooledObject>();
            poolObject.PoolInfo = info;
            info.PoolCount++;
            // Awake does not run while the instance is inactive (an inactive source prefab),
            // so make sure the cached component references exist before the caller uses them.
            poolObject.CacheComponents();
            poolObject.SubscribePoolDeactivateEvent();

            return poolObject;
        }

        /// <summary>
        /// Instantiates a new instance that is still inactive, so the PooledObject component is
        /// in place before the prefab's own Awake and OnEnable run. The caller activates it.
        /// </summary>
        public PooledObject CreateInstance(PoolInfo info)
        {
            GameObject instance = GameObject.Instantiate(info.Prefab, _autoPool.InactiveRoot, false);
            instance.SetActive(false);
            return AddPoolObjectComponent(instance, info);
        }

        private PoolInfo GetPoolInfo(Stack<GameObject> pool, GameObject prefab, Transform parent)
        {
            PoolInfo info = new PoolInfo();
            info.Pool = pool;
            info.Parent = parent;
            info.Prefab = prefab;
            return info;
        }

        private GenericPoolInfo GetGenericPoolInfo<T>(Stack<IPoolGeneric> pool) where T : class, new()
        {
            GenericPoolInfo genericPool = new GenericPoolInfo();
            genericPool.Pool = pool;
            genericPool.Type = typeof(T);
            return genericPool;
        }
    }
}
