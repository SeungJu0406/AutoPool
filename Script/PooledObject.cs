using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AutoPool_Tool
{
    /// <summary>
    /// Attached to every pooled GameObject to track pool state, fire lifecycle callbacks,
    /// and cache frequently accessed components.
    /// </summary>
    public class PooledObject : MonoBehaviour
    {
        /// <summary>
        /// Pool metadata for the pool this object belongs to.
        /// </summary>
        public PoolInfo PoolInfo;

        /// <summary>
        /// Cached reference to an IPooledObject implementation on this GameObject, if any.
        /// </summary>
        IPooledObject _poolObject;

        /// <summary>
        /// True while this instance is checked out of the pool.
        /// Pool accounting is driven by this flag instead of OnEnable/OnDisable so that
        /// enabling or disabling a parent object cannot corrupt ActiveCount.
        /// </summary>
        public bool IsCheckedOut { get; private set; }

        /// <summary>
        /// Increases every time this instance is checked out, so a pending ReturnWhen can tell
        /// the use it was started for from a later one.
        /// </summary>
        public int UseId { get; private set; }

        /// <summary>
        /// True once this instance has been released (returned counts to the pool and destroyed),
        /// used to keep the release path idempotent.
        /// </summary>
        private bool _isReleased;

        /// <summary>
        /// Cached Rigidbody to avoid repeated GetComponent calls on sleep/wake.
        /// </summary>
        public Rigidbody CachedRb { get; private set; }

        /// <summary>
        /// Cached Rigidbody2D to avoid repeated GetComponent calls on sleep/wake.
        /// </summary>
        public Rigidbody2D CachedRb2D { get; private set; }

        /// <summary>
        /// Fired when the object is returned to the pool or destroyed.
        /// Used internally to cancel pending delayed-return coroutines.
        /// </summary>
        public event Action OnReturn;

        /// <summary>
        /// Scheduled returns of the current use. The pool runs them; they are kept here as well
        /// so the instance can finish them itself if the pool goes away first.
        /// </summary>
        private float _returnTime = float.PositiveInfinity;
        private List<Func<bool>> _returnConditions;
        private bool _ownsReturn;

        private void Awake()
        {
            CacheComponents();
        }

        private void OnEnable()
        {
            // Deactivating a parent stops coroutines, so pick the wait up again.
            if (_ownsReturn)
                StartCoroutine(OwnReturnRoutine());
        }

        private void OnDestroy()
        {
            Release();
        }

        /// <summary>
        /// Caches the components this object needs at runtime.
        /// Called from Awake, and again when the pool adds this component to an
        /// inactive instance (where Awake has not run yet).
        /// </summary>
        public void CacheComponents()
        {
            _poolObject = GetComponent<IPooledObject>();
            CachedRb = GetComponent<Rigidbody>();
            CachedRb2D = GetComponent<Rigidbody2D>();
        }

        /// <summary>
        /// Marks this instance as checked out of the pool and increments the active count.
        /// </summary>
        public void MarkCheckedOut()
        {
            if (PoolInfo == null || IsCheckedOut)
                return;

            IsCheckedOut = true;
            UseId++;
            PoolInfo.ActiveCount++;
            if (PoolInfo.PoolCount < PoolInfo.ActiveCount)
                PoolInfo.PoolCount = PoolInfo.ActiveCount;
        }

        /// <summary>
        /// Marks this instance as parked in the pool and decrements the active count.
        /// </summary>
        public void MarkReturned()
        {
            if (IsCheckedOut == false)
                return;

            IsCheckedOut = false;
            _returnTime = float.PositiveInfinity;
            _returnConditions?.Clear();
            _ownsReturn = false;
            if (PoolInfo != null)
                PoolInfo.ActiveCount--;
        }

        /// <summary>Remembers a delayed return of the current use.</summary>
        public void ScheduleReturn(float delay)
        {
            _returnTime = Mathf.Min(_returnTime, Time.time + delay);
        }

        /// <summary>Remembers a conditional return of the current use.</summary>
        public void ScheduleReturn(Func<bool> condition)
        {
            if (_returnConditions == null)
                _returnConditions = new List<Func<bool>>(1);
            _returnConditions.Add(condition);
        }

        /// <summary>
        /// Called when the pool is destroyed (its scene was unloaded) while this instance lives
        /// on in another scene: the instance finishes its own scheduled returns from here.
        /// </summary>
        public void TakeOverReturn()
        {
            if (IsCheckedOut == false)
                return;
            if (float.IsPositiveInfinity(_returnTime) && (_returnConditions == null || _returnConditions.Count == 0))
                return;

            _ownsReturn = true;
            if (isActiveAndEnabled)
                StartCoroutine(OwnReturnRoutine());
        }

        private IEnumerator OwnReturnRoutine()
        {
            while (IsCheckedOut && IsReturnDue() == false)
                yield return null;

            // Goes to the current pool, or destroys the instance when there is none.
            if (IsCheckedOut)
                ObjectPool.Return(gameObject);
        }

        private bool IsReturnDue()
        {
            if (Time.time >= _returnTime)
                return true;
            if (_returnConditions == null)
                return false;

            foreach (Func<bool> condition in _returnConditions)
            {
                if (condition())
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Moves this instance, with its counts and events, to another pool entry.
        /// </summary>
        public void MoveToPool(PoolInfo info)
        {
            if (PoolInfo != null)
            {
                PoolInfo.PoolCount--;
                PoolInfo.OnPoolDormant -= DestroyObject;
            }

            PoolInfo = info;
            info.PoolCount++;
            SubscribePoolDeactivateEvent();
        }

        /// <summary>
        /// Forwards the create-from-pool event to the IPooledObject implementation, if present.
        /// </summary>
        public void OnCreateFromPool()
        {
            if (_poolObject != null)
                _poolObject.OnCreateFromPool();
        }

        /// <summary>
        /// Forwards the return-to-pool event to the IPooledObject implementation, if present.
        /// </summary>
        public void OnReturnToPool()
        {
            if (_poolObject != null)
                _poolObject.OnReturnToPool();
        }

        /// <summary>
        /// Notifies listeners (delayed-return coroutines, debug hooks) that this instance
        /// left active use.
        /// </summary>
        public void NotifyReturn()
        {
            OnReturn?.Invoke();
        }

        /// <summary>
        /// Registers DestroyObject to be called when the pool goes dormant,
        /// so preloaded objects are cleaned up automatically.
        /// </summary>
        public void SubscribePoolDeactivateEvent()
        {
            if (PoolInfo != null)
                PoolInfo.OnPoolDormant += DestroyObject;
        }

        private void DestroyObject()
        {
            // Instances already parked in the pool received OnReturnToPool when they were
            // returned; only the ones still checked out need the callback here.
            if (IsCheckedOut)
                OnReturnToPool();

            // Release the counters up front: Destroy is deferred to the end of the frame,
            // so waiting for OnDestroy would leave PoolCount/ActiveCount stale for the
            // rest of the frame (a SetPreload right after ClearPool would under-allocate).
            Release();
            Destroy(gameObject);
        }

        /// <summary>
        /// Returns this instance's counts to the pool and unsubscribes pool events.
        /// Idempotent: only the first call has an effect.
        /// </summary>
        private void Release()
        {
            if (_isReleased)
                return;
            _isReleased = true;

            MarkReturned();
            NotifyReturn();

            if (PoolInfo == null)
                return;

            PoolInfo.PoolCount--;
            PoolInfo.OnPoolDormant -= DestroyObject;
        }
    }
}
