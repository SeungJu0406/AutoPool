using System;
using System.Collections.Generic;
using UnityEngine;

namespace AutoPool_Tool
{
    /// <summary>
    /// Handles preloading (warm-up) and clearing of GameObject and generic pools.
    /// </summary>
    public class AutoPoolPreloadHandler
    {
        MainAutoPool _autoPool;

        public AutoPoolPreloadHandler(MainAutoPool autoPool)
        {
            _autoPool = autoPool;
        }

        /// <summary>Pre-warms the prefab pool to at least <paramref name="count"/> instances.</summary>
        public IPoolInfoReadOnly SetPreload(GameObject prefab, int count)
        {
            PoolInfo info = _autoPool.FindPool(prefab);
            return ProcessPreload(info, count);
        }

        /// <summary>Pre-warms the Component prefab pool to at least <paramref name="count"/> instances.</summary>
        public IPoolInfoReadOnly SetPreload<T>(T prefab, int count) where T : Component
        {
            PoolInfo info = _autoPool.FindPool(PoolSafe.GameObjectOf(prefab));
            return ProcessPreload(info, count);
        }

        /// <summary>Pre-warms the Resources pool to at least <paramref name="count"/> instances.</summary>
        public IPoolInfoReadOnly SetResourcesPreload(string resources, int count)
        {
            PoolInfo info = _autoPool.FindResourcesPool(resources);
            return ProcessPreload(info, count);
        }

        /// <summary>
        /// Instantiates instances until PoolCount reaches <paramref name="count"/>.
        /// Each instance is deactivated and pushed onto the pool stack.
        /// </summary>
        private IPoolInfoReadOnly ProcessPreload(PoolInfo info, int count)
        {
            if (info == null)
            {
                Debug.LogError("The pool information is invalid.");
                return null;
            }

            if (info.Prefab == null)
            {
                Debug.LogError("The pooled prefab has been unloaded or destroyed.");
                return null;
            }

            while (info.PoolCount < count)
            {
                GameObject instance = GameObject.Instantiate(info.Prefab);
                _autoPool.AddPoolObjectComponent(instance, info);
                instance.transform.SetParent(info.Parent, false);
                instance.SetActive(false);
                info.Pool.Push(instance);
            }

            return info;
        }

        /// <summary>Destroys all pooled instances for the given prefab.</summary>
        public IPoolInfoReadOnly ClearPool(GameObject prefab)
        {
            PoolInfo info = _autoPool.FindPool(prefab);
            ClearPool(info);
            return info;
        }

        /// <summary>Destroys all pooled instances for the given Component prefab.</summary>
        public IPoolInfoReadOnly ClearPool<T>(T prefab) where T : Component
        {
            PoolInfo info = _autoPool.FindPool(PoolSafe.GameObjectOf(prefab));
            ClearPool(info);
            return info;
        }

        /// <summary>Destroys all pooled instances for the given Resources path.</summary>
        public IPoolInfoReadOnly ClearResourcesPool(string resources)
        {
            PoolInfo info = _autoPool.FindResourcesPool(resources);
            ClearPool(info);
            return info;
        }

        /// <summary>Destroys all instances in the generic pool for type <typeparamref name="T"/>.</summary>
        public IGenericPoolInfoReadOnly ClearGenericPool<T>() where T : class, IPoolGeneric, new()
        {
            GenericPoolInfo info = _autoPool.FindGenericPool<T>();
            ClearGenericPool(info);
            return info;
        }

        /// <summary>
        /// Destroys every instance of this pool, including the ones currently checked out,
        /// then replaces the stack with a fresh empty one.
        /// </summary>
        public void ClearPool(PoolInfo info)
        {
            if (info == null)
                return;

            info.OnPoolDormant?.Invoke();
            // Every instance unsubscribes itself while being released, but clear the delegate
            // anyway so a second ClearPool in the same frame cannot destroy them twice
            // (Destroy is deferred to the end of the frame).
            info.OnPoolDormant = null;
            info.Pool = new Stack<GameObject>();
            info.IsActive = false;
        }

        /// <summary>
        /// Drops every instance parked in the generic pool. Instances that are still checked
        /// out keep working and are pushed onto the fresh stack when they are returned.
        /// </summary>
        public void ClearGenericPool(GenericPoolInfo info)
        {
            if (info == null)
                return;

            // Pooled instances already received OnReturnToPool when they were returned,
            // so they are simply dropped here instead of being notified a second time.
            info.PoolCount -= info.Pool.Count;
            info.Pool = new Stack<IPoolGeneric>();
            info.OnPoolDormant?.Invoke();
            info.IsActive = false;
        }
    }
}
