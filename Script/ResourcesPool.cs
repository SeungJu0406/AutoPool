using UnityEngine;

namespace AutoPool_Tool
{
    /// <summary>
    /// Static helper for pooling prefabs loaded from the Resources folder.
    /// Shares the single MainAutoPool owned by <see cref="ObjectPool"/>, so an instance
    /// obtained here can be returned through either facade.
    /// </summary>
    public static class ResourcesPool
    {
        /// <summary>Returns pool info for the given Resources path.</summary>
        public static IPoolInfoReadOnly GetInfo(string name) => ObjectPool.Instance?.GetResourcesInfo(name);

        /// <summary>Pre-warms the Resources pool to at least <paramref name="count"/> instances.</summary>
        public static IPoolInfoReadOnly SetPreload(string name, int count) => ObjectPool.Instance?.SetResourcesPreload(name, count);

        /// <summary>Destroys all pooled instances for the given Resources path.</summary>
        public static IPoolInfoReadOnly ClearPool(string name) => ObjectPool.Instance?.ClearResourcesPool(name);

        /// <summary>Retrieves a GameObject from the Resources pool.</summary>
        public static GameObject Get(string name) => ObjectPool.Instance?.ResourcesGet(name);

        /// <summary>Retrieves a Resources-path GameObject and parents it under <paramref name="transform"/>.</summary>
        public static GameObject Get(string name, Transform transform, bool worldPositionStay = false)
            => ObjectPool.Instance?.ResourcesGet(name, transform, worldPositionStay);

        /// <summary>Retrieves a Resources-path GameObject at the given position and rotation.</summary>
        public static GameObject Get(string name, Vector3 pos, Quaternion rot) => ObjectPool.Instance?.ResourcesGet(name, pos, rot);

        /// <summary>Retrieves a Component from the Resources pool.</summary>
        public static T Get<T>(string name) where T : Component => ObjectPool.Instance?.ResourcesGet<T>(name);

        /// <summary>Retrieves a Resources-path Component and parents it under <paramref name="transform"/>.</summary>
        public static T Get<T>(string name, Transform transform, bool worldPositionStay = false) where T : Component
            => ObjectPool.Instance?.ResourcesGet<T>(name, transform, worldPositionStay);

        /// <summary>Retrieves a Resources-path Component at the given position and rotation.</summary>
        public static T Get<T>(string name, Vector3 pos, Quaternion rot) where T : Component
            => ObjectPool.Instance?.ResourcesGet<T>(name, pos, rot);

        /// <summary>Returns a GameObject to the Resources pool.</summary>
        public static IPoolInfoReadOnly Return(GameObject instance) => ObjectPool.Return(instance);

        /// <summary>Returns a Component's GameObject to the Resources pool.</summary>
        public static IPoolInfoReadOnly Return<T>(T instance) where T : Component => ObjectPool.Return(instance);
    }
}
