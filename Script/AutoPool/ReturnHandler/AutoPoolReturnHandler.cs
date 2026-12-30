using System;
using System.Collections;
using UnityEngine;

namespace AutoPool_Tool
{
    /// <summary>
    /// Handles returning GameObject and generic instances to the pool,
    /// both immediately and after a timed delay.
    /// </summary>
    public class AutoPoolReturnHandler
    {
        MainAutoPool _autoPool;

        public AutoPoolReturnHandler(MainAutoPool autoPool)
        {
            _autoPool = autoPool;
        }

        #region ReturnPool

        /// <summary>Returns a GameObject instance to the pool immediately.</summary>
        public IPoolInfoReadOnly Return(GameObject instance)
        {
            return ProcessReturn(instance);
        }

        /// <summary>Returns a Component's GameObject to the pool immediately.</summary>
        public IPoolInfoReadOnly Return<T>(T instance) where T : Component
        {
            if (instance == null)
                return null;

            return ProcessReturn(instance.gameObject);
        }

        /// <summary>
        /// Starts a coroutine that returns <paramref name="instance"/> to the pool after
        /// <paramref name="delay"/> seconds. If the object leaves active use earlier
        /// (returned by hand or destroyed) the coroutine is cancelled to avoid a double-return.
        /// Note: the delay is measured in scaled time, so it is frozen while Time.timeScale is 0.
        /// </summary>
        public void Return(GameObject instance, float delay)
        {
            if (instance == null)
                return;

            PooledObject pooledObject = instance.GetComponent<PooledObject>();
            if (pooledObject == null)
                return;
            if (pooledObject.IsCheckedOut == false)
                return;

            pooledObject.ScheduleReturn(delay);

            CoroutineRef coroutineRef = new CoroutineRef();
            coroutineRef.coroutine = _autoPool.StartCoroutine(
                ReturnRoutine(instance, pooledObject, delay, coroutineRef));

            Action callback = null;
            callback = () =>
            {
                // _autoPool can already be gone when this fires during a scene unload
                // or application quit, so never call into it unchecked.
                if (coroutineRef.coroutine != null && _autoPool != null)
                    _autoPool.StopCoroutine(coroutineRef.coroutine);

                coroutineRef.coroutine = null;
                pooledObject.OnReturn -= callback;
            };

            pooledObject.OnReturn += callback;
        }

        /// <summary>Returns a Component's GameObject to the pool after <paramref name="delay"/> seconds.</summary>
        public void Return<T>(T instance, float delay) where T : Component
        {
            if (instance == null)
                return;

            Return(instance.gameObject, delay);
        }

        /// <summary>Returns a generic instance to the pool immediately.</summary>
        public IGenericPoolInfoReadOnly GenericReturn<T>(T instance) where T : class, IPoolGeneric, new()
        {
            if (instance == null)
                return null;

            IPoolGeneric poolGeneric = instance;
            if (poolGeneric.Pool == null || poolGeneric.Pool.IsActive == false)
                return null;

            GenericPoolInfo genericPool = _autoPool.FindGenericPool<T>();
            if (genericPool == null)
            {
                Debug.LogError($"Generic Pool for {typeof(T)} not found.");
                return null;
            }

            poolGeneric.Pool.IsActive = false;
            genericPool.ActiveCount--;
            genericPool.Pool.Push(instance);
            poolGeneric.OnReturnToPool();
            poolGeneric.Pool.Return();

            return genericPool;
        }

        /// <summary>
        /// Returns a generic instance to the pool after <paramref name="delay"/> seconds.
        /// Cancelled if the instance is returned by hand before the delay elapses, so a
        /// re-acquired instance is never yanked back while it is still in use.
        /// </summary>
        public void GenericReturn<T>(T instance, float delay) where T : class, IPoolGeneric, new()
        {
            if (instance == null)
                return;

            IPoolGeneric poolGeneric = instance;
            if (poolGeneric.Pool == null || poolGeneric.Pool.IsActive == false)
                return;

            PoolGenericInfo genericInfo = poolGeneric.Pool;

            CoroutineRef coroutineRef = new CoroutineRef();
            coroutineRef.coroutine = _autoPool.StartCoroutine(
                GenericReturnRoutine(instance, delay, coroutineRef));

            Action callback = null;
            callback = () =>
            {
                // _autoPool can already be gone when this fires during a scene unload
                // or application quit, so never call into it unchecked.
                if (coroutineRef.coroutine != null && _autoPool != null)
                    _autoPool.StopCoroutine(coroutineRef.coroutine);

                coroutineRef.coroutine = null;
                genericInfo.OnReturn -= callback;
            };

            genericInfo.OnReturn += callback;
        }

        private IEnumerator GenericReturnRoutine<T>(T instance, float delay, CoroutineRef coroutineRef) where T : class, IPoolGeneric, new()
        {
            yield return _autoPool.Second(delay);
            if (instance == null)
                yield break;

            IPoolGeneric poolGeneric = instance;
            if (poolGeneric.Pool == null || poolGeneric.Pool.IsActive == false)
                yield break;

            coroutineRef.coroutine = null;
            GenericReturn(instance);
        }

        IEnumerator ReturnRoutine(GameObject instance, PooledObject pooledObject, float delay, CoroutineRef coroutineRef)
        {
            yield return _autoPool.Second(delay);
            if (instance == null || pooledObject == null)
                yield break;

            if (pooledObject.IsCheckedOut == false)
                yield break;

            coroutineRef.coroutine = null;
            Return(instance);
        }

        #endregion

        /// <summary>
        /// Core return logic: fires OnReturnToPool while the object is still where it was used,
        /// then re-parents it under the pool root, resets transform to prefab defaults, sleeps
        /// physics, deactivates the object, and pushes it back onto the stack.
        /// </summary>
        private IPoolInfoReadOnly ProcessReturn(GameObject instance)
        {
            if (instance == null)
                return null;

            PooledObject poolObject = instance.GetComponent<PooledObject>();
            if (poolObject == null)
                return null;

            // Guarding on the checked-out flag rather than activeSelf: it blocks a double
            // return (which would push the same instance onto the stack twice) while still
            // allowing an instance the caller already deactivated by hand to be returned.
            if (poolObject.IsCheckedOut == false)
                return null;

            if (poolObject.PoolInfo == null)
            {
                Debug.LogError($"{instance.name} has no pool information and cannot be returned.");
                return null;
            }

            PoolInfo info = _autoPool.FindPool(poolObject.PoolInfo.Prefab);
            if (info == null || info.Prefab == null)
                return null;

            // Mark it returned before any user callback runs: a Return() called again from
            // OnReturnToPool or OnDisable must be ignored, not pushed onto the stack twice.
            poolObject.MarkReturned();

            // The pool was recreated (e.g. after a scene change): join the new one.
            if (poolObject.PoolInfo != info)
                poolObject.MoveToPool(info);

            // Before the reset, so the callback can still use the position and parent
            // (spawn an effect where the object died, for example).
            poolObject.OnReturnToPool();

            // Keep local values while re-parenting: preserving the world size here rewrites the
            // scale, and the sizeDelta of a stretched RectTransform, on every single return.
            instance.transform.SetParent(info.Parent, false);
            ResetTransform(instance.transform, info.Prefab.transform);

            _autoPool.SleepRigidbody(poolObject);
            // The caller may have deactivated it already (even from its own OnDisable).
            if (instance.activeSelf)
                instance.SetActive(false);
            info.Pool.Push(instance);

            poolObject.NotifyReturn();

            return info;
        }

        /// <summary>
        /// Restores the local transform of the prefab, including the RectTransform layout of UI.
        /// </summary>
        private static void ResetTransform(Transform target, Transform source)
        {
            if (target is RectTransform rect && source is RectTransform sourceRect)
            {
                rect.anchorMin = sourceRect.anchorMin;
                rect.anchorMax = sourceRect.anchorMax;
                rect.pivot = sourceRect.pivot;
                rect.sizeDelta = sourceRect.sizeDelta;
                rect.anchoredPosition3D = sourceRect.anchoredPosition3D;
            }
            else
            {
                target.localPosition = source.localPosition;
            }

            target.localRotation = source.localRotation;
            target.localScale = source.localScale;
        }
    }
}
