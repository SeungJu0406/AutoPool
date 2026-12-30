using System;
using System.Collections;
using UnityEngine;

namespace AutoPool_Tool
{
    /// <summary>
    /// Null-safe helpers shared by the pool handlers.
    /// </summary>
    internal static class PoolSafe
    {
        /// <summary>
        /// Returns the Component's GameObject, or null when the Component itself is null or
        /// already destroyed. Keeps a null prefab reference from throwing before the pool
        /// gets a chance to report it.
        /// </summary>
        internal static GameObject GameObjectOf<T>(T component) where T : Component
        {
            return component == null ? null : component.gameObject;
        }
    }

    /// <summary>
    /// Extension methods for fluent pool return, conditional return, and debug logging
    /// on pooled GameObjects, Components, and generic pool objects.
    /// </summary>
    public static class PoolExtensions
    {
        /// <summary>
        /// Returns this GameObject to the pool after <paramref name="delay"/> seconds.
        /// The delay uses scaled time, so it is frozen while Time.timeScale is 0.
        /// Supports method chaining.
        /// </summary>
        public static GameObject ReturnAfter(this GameObject pooledObj, float delay)
        {
            ObjectPool.Return(pooledObj, delay);
            return pooledObj;
        }

        /// <summary>
        /// Returns this Component's GameObject to the pool after <paramref name="delay"/> seconds.
        /// The delay uses scaled time, so it is frozen while Time.timeScale is 0.
        /// Supports method chaining.
        /// </summary>
        public static T ReturnAfter<T>(this T pooledObj, float delay) where T : Component
        {
            ObjectPool.Return(pooledObj, delay);
            return pooledObj;
        }

        /// <summary>
        /// Returns this generic pool object after <paramref name="delay"/> seconds.
        /// Supports method chaining.
        /// </summary>
        public static T ReturnAfterGeneric<T>(this T poolGeneric, float delay) where T : class, IPoolGeneric, new()
        {
            ObjectPool.ReturnGeneric(poolGeneric, delay);
            return poolGeneric;
        }

        /// <summary>
        /// Returns this GameObject to the pool once <paramref name="condition"/> becomes true.
        /// The watch is dropped if the instance leaves the pool's active set first.
        /// Supports method chaining.
        /// </summary>
        public static GameObject ReturnWhen(this GameObject pooledObj, Func<bool> condition)
        {
            StartReturnWhen(pooledObj, condition);
            return pooledObj;
        }

        /// <summary>
        /// Returns this Component's GameObject to the pool once <paramref name="condition"/> becomes true.
        /// Supports method chaining.
        /// </summary>
        public static T ReturnWhen<T>(this T pooledObj, Func<bool> condition) where T : Component
        {
            StartReturnWhen(PoolSafe.GameObjectOf(pooledObj), condition);
            return pooledObj;
        }

        /// <summary>
        /// Returns this generic pool object once <paramref name="condition"/> becomes true.
        /// Supports method chaining.
        /// </summary>
        public static T ReturnWhenGeneric<T>(this T pooledObj, Func<bool> condition) where T : class, IPoolGeneric, new()
        {
            if (pooledObj == null || condition == null || pooledObj.Pool == null)
                return pooledObj;

            MainAutoPool pool = ObjectPool.Instance;
            if (pool == null)
                return pooledObj;

            pool.StartCoroutine(ReturnWhenCoroutine(pooledObj, condition));
            return pooledObj;
        }

        /// <summary>
        /// Logs the pool's current active/total count to the console (editor only).
        /// Supports method chaining.
        /// </summary>
        public static GameObject OnDebug(this GameObject instance, string log = default)
        {
#if UNITY_EDITOR
            IPoolInfoReadOnly poolInfo = GetPoolInfo(instance);
            if (poolInfo == null)
                return instance;

            if (log == default)
                Debug.Log($"[Pool] {poolInfo.Name} (Active : {poolInfo.ActiveCount} / {poolInfo.PoolCount})");
            else
                Debug.Log($"[Pool] {poolInfo.Name} (Active : {poolInfo.ActiveCount} / {poolInfo.PoolCount}) \n [Log] : {log}");
#endif
            return instance;
        }

        /// <summary>
        /// Logs pool state for a Component or generic pool object to the console (editor only).
        /// Supports method chaining.
        /// </summary>
        public static T OnDebug<T>(this T instance, string log = default)
        {
#if UNITY_EDITOR
            if (instance == null)
                return instance;

            if (instance is Component component)
            {
                OnDebug(component.gameObject, log);
                return instance;
            }
            if (instance is IPoolGeneric poolGeneric)
            {
                if (poolGeneric.Pool == null || poolGeneric.Pool.PoolInfo == null)
                    return instance;

                IGenericPoolInfoReadOnly poolInfo = poolGeneric.Pool.PoolInfo;
                if (log == default)
                    Debug.Log($"[Pool] {poolInfo.Type} (Active : {poolInfo.ActiveCount} / {poolInfo.PoolCount})");
                else
                    Debug.Log($"[Pool] {poolInfo.Type} (Active : {poolInfo.ActiveCount} / {poolInfo.PoolCount}) \n [Log] : {log}");
                return instance;
            }

            Debug.Log($"[Unknown] {instance.GetType()} \n [Log] : {log}");
#endif
            return instance;
        }

        /// <summary>
        /// Logs pool state the next time this GameObject is returned to the pool (editor only).
        /// Supports method chaining.
        /// </summary>
        public static GameObject OnDebugReturn(this GameObject instance, string log = default)
        {
#if UNITY_EDITOR
            if (instance == null)
                return instance;

            PooledObject pooledObject = instance.GetComponent<PooledObject>();
            if (pooledObject == null || pooledObject.PoolInfo == null)
                return instance;

            IPoolInfoReadOnly poolInfo = pooledObject.PoolInfo;

            Action callback = null;
            callback = () =>
            {
                if (log == default)
                    Debug.Log($"[Pool] {poolInfo.Name} (Active : {poolInfo.ActiveCount} / {poolInfo.PoolCount})");
                else
                    Debug.Log($"[Pool] {poolInfo.Name} (Active : {poolInfo.ActiveCount} / {poolInfo.PoolCount}) \n [Log] : {log}");

                pooledObject.OnReturn -= callback;
            };

            pooledObject.OnReturn += callback;
#endif
            return instance;
        }

        /// <summary>
        /// Logs pool state the next time this Component or generic object is returned (editor only).
        /// Supports method chaining.
        /// </summary>
        public static T OnDebugReturn<T>(this T instance, string log = default)
        {
#if UNITY_EDITOR
            if (instance == null)
                return instance;

            if (instance is Component component)
            {
                OnDebugReturn(component.gameObject, log);
                return instance;
            }
            if (instance is IPoolGeneric poolGeneric)
            {
                if (poolGeneric.Pool == null || poolGeneric.Pool.PoolInfo == null)
                    return instance;

                IGenericPoolInfoReadOnly poolInfo = poolGeneric.Pool.PoolInfo;
                Action callback = null;

                callback = () =>
                {
                    if (log == default)
                        Debug.Log($"[Pool] {poolInfo.Type} (Active : {poolInfo.ActiveCount} / {poolInfo.PoolCount})");
                    else
                        Debug.Log($"[Pool] {poolInfo.Type} (Active : {poolInfo.ActiveCount} / {poolInfo.PoolCount}) \n [Log] : {log}");

                    poolGeneric.Pool.OnReturn -= callback;
                };

                poolGeneric.Pool.OnReturn += callback;
                return instance;
            }
#endif
            return instance;
        }

        /// <summary>
        /// Logs the pool info object's current active/total count (editor only).
        /// Supports method chaining.
        /// </summary>
        public static IPoolInfoReadOnly OnDebug(this IPoolInfoReadOnly poolInfo, string log = default)
        {
#if UNITY_EDITOR
            if (poolInfo == null || poolInfo.Prefab == null)
                return poolInfo;

            if (log == default)
                Debug.Log($"[Pool] {poolInfo.Name} (Active : {poolInfo.ActiveCount} / {poolInfo.PoolCount})");
            else
                Debug.Log($"[Pool] {poolInfo.Name} (Active : {poolInfo.ActiveCount} / {poolInfo.PoolCount}) \n [Log] : {log}");
#endif
            return poolInfo;
        }

        /// <summary>
        /// Logs the generic pool info object's current active/total count (editor only).
        /// Supports method chaining.
        /// </summary>
        public static IGenericPoolInfoReadOnly OnDebug(this IGenericPoolInfoReadOnly poolInfo, string log = default)
        {
#if UNITY_EDITOR
            if (poolInfo == null)
                return null;

            if (log == default)
                Debug.Log($"[Pool] {poolInfo.Type} (Active : {poolInfo.ActiveCount} / {poolInfo.PoolCount})");
            else
                Debug.Log($"[Pool] {poolInfo.Type} (Active : {poolInfo.ActiveCount} / {poolInfo.PoolCount}) \n [Log] : {log}");
#endif
            return poolInfo;
        }

        /// <summary>
        /// Returns the existing component of type <typeparamref name="T"/> on <paramref name="obj"/>,
        /// or adds and returns a new one if none exists.
        /// </summary>
        public static T GetOrAddComponent<T>(this GameObject obj) where T : Component
        {
            return obj.TryGetComponent(out T comp) ? comp : obj.AddComponent<T>();
        }

#if UNITY_EDITOR
        private static IPoolInfoReadOnly GetPoolInfo(GameObject instance)
        {
            if (instance == null)
                return null;

            PooledObject pooledObject = instance.GetComponent<PooledObject>();
            if (pooledObject == null || pooledObject.PoolInfo == null || pooledObject.PoolInfo.Prefab == null)
                return null;

            return pooledObject.PoolInfo;
        }
#endif

        #region ReturnWhenCoroutine

        private static void StartReturnWhen(GameObject pooledObj, Func<bool> condition)
        {
            if (pooledObj == null || condition == null)
                return;

            PooledObject pooledObject = pooledObj.GetComponent<PooledObject>();
            if (pooledObject == null)
            {
                Debug.LogError($"{pooledObj.name} is not a pooled object, ReturnWhen was ignored.");
                return;
            }

            MainAutoPool pool = ObjectPool.Instance;
            if (pool == null)
                return;

            if (pooledObject.IsCheckedOut == false)
                return;

            pooledObject.ScheduleReturn(condition);
            pool.StartCoroutine(ReturnWhenCoroutine(pooledObject, condition));
        }

        static IEnumerator ReturnWhenCoroutine(PooledObject pooledObj, Func<bool> condition)
        {
            // Bail out as soon as the instance is destroyed or returned by another path,
            // otherwise the coroutine would touch a dead object or force a double return.
            // It may also be returned and handed out again between two frames, hence UseId.
            int useId = pooledObj.UseId;
            while (pooledObj != null && pooledObj.IsCheckedOut && pooledObj.UseId == useId && condition() == false)
                yield return null;

            if (pooledObj == null || pooledObj.IsCheckedOut == false || pooledObj.UseId != useId)
                yield break;

            ObjectPool.Return(pooledObj.gameObject);
        }

        static IEnumerator ReturnWhenCoroutine<T>(T pooledObj, Func<bool> condition) where T : class, IPoolGeneric, new()
        {
            int useId = pooledObj.Pool.UseId;
            while (pooledObj.Pool != null && pooledObj.Pool.IsActive && pooledObj.Pool.UseId == useId && condition() == false)
                yield return null;

            if (pooledObj.Pool == null || pooledObj.Pool.IsActive == false || pooledObj.Pool.UseId != useId)
                yield break;

            ObjectPool.ReturnGeneric(pooledObj);
        }

        #endregion
    }
}
