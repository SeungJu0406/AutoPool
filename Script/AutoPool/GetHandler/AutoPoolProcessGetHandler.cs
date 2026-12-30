using UnityEngine;
using UnityEngine.SceneManagement;

namespace AutoPool_Tool
{
    /// <summary>
    /// Low-level handler that pops an instance from the pool stack (or instantiates a new one),
    /// then applies position, rotation, parent, and activation.
    /// </summary>
    public class AutoPoolProcessGetHandler
    {
        MainAutoPool _autoPool;

        public AutoPoolProcessGetHandler(AutoPoolGetHandler getHandler, MainAutoPool autoPool)
        {
            _autoPool = autoPool;
        }

        /// <summary>
        /// Pops a pooled instance and activates it at the prefab's own position and rotation, or instantiates a new one
        /// if the pool is empty.
        /// </summary>
        public GameObject ProcessGet(PoolInfo info)
        {
            if (IsInvalid(info))
                return null;

            GameObject instance;
            PooledObject poolObject;

            if (_autoPool.FindObject(info))
            {
                instance = info.Pool.Pop();
                poolObject = instance.GetComponent<PooledObject>();
                _autoPool.WakeUpRigidBody(poolObject);

                instance.transform.SetParent(null, false);
                instance.transform.position = info.Prefab.transform.position;
                instance.transform.rotation = info.Prefab.transform.rotation;
                instance.transform.localScale = info.Prefab.transform.localScale;
                // Move scenes while it is still a root: OnEnable may re-parent the object.
                SceneManager.MoveGameObjectToScene(instance, SceneManager.GetActiveScene());
            }
            else
            {
                poolObject = _autoPool.CreateInstance(info);
                instance = poolObject.gameObject;
                instance.transform.SetParent(null, false);
                SceneManager.MoveGameObjectToScene(instance, SceneManager.GetActiveScene());
            }

            Activate(poolObject);
            return instance;
        }

        /// <summary>
        /// Pops a pooled instance and places it under <paramref name="transform"/>,
        /// or instantiates a new one via Unity's Instantiate overload.
        /// </summary>
        public GameObject ProcessGet(PoolInfo info, Transform transform, bool worldPositionStay = false)
        {
            if (IsInvalid(info))
                return null;

            GameObject instance;
            PooledObject poolObject;

            if (_autoPool.FindObject(info))
            {
                instance = info.Pool.Pop();
                poolObject = instance.GetComponent<PooledObject>();
                _autoPool.WakeUpRigidBody(poolObject);

                instance.transform.SetParent(transform, worldPositionStay);
                if (!worldPositionStay)
                    instance.transform.localScale = info.Prefab.transform.localScale;
            }
            else
            {
                poolObject = _autoPool.CreateInstance(info);
                instance = poolObject.gameObject;
                instance.transform.SetParent(transform, worldPositionStay);
            }

            Activate(poolObject);
            return instance;
        }

        /// <summary>
        /// Pops a pooled instance and places it at the given position and rotation,
        /// or instantiates a new one.
        /// </summary>
        public GameObject ProcessGet(PoolInfo info, Vector3 pos, Quaternion rot)
        {
            if (IsInvalid(info))
                return null;

            GameObject instance;
            PooledObject poolObject;

            if (_autoPool.FindObject(info))
            {
                instance = info.Pool.Pop();
                poolObject = instance.GetComponent<PooledObject>();
                _autoPool.WakeUpRigidBody(poolObject);

                instance.transform.SetParent(null, false);
                instance.transform.position = pos;
                instance.transform.rotation = rot;
                instance.transform.localScale = info.Prefab.transform.localScale;
                // Move scenes while it is still a root: OnEnable may re-parent the object.
                SceneManager.MoveGameObjectToScene(instance, SceneManager.GetActiveScene());
            }
            else
            {
                poolObject = _autoPool.CreateInstance(info);
                instance = poolObject.gameObject;
                instance.transform.SetParent(null, false);
                instance.transform.SetPositionAndRotation(pos, rot);
                SceneManager.MoveGameObjectToScene(instance, SceneManager.GetActiveScene());
            }

            Activate(poolObject);
            return instance;
        }

        /// <summary>
        /// Pops or creates a generic instance of type <typeparamref name="T"/>
        /// and marks it active in the pool.
        /// </summary>
        public T ProcessGenericGet<T>(GenericPoolInfo poolInfo) where T : class, IPoolGeneric, new()
        {
            if (poolInfo == null)
            {
                Debug.LogError($"The generic pool for {typeof(T)} is invalid.");
                return null;
            }

            T instance;
            IPoolGeneric poolGeneric;

            if (_autoPool.FindGeneric<T>(poolInfo))
            {
                poolGeneric = poolInfo.Pool.Pop();
                instance = (T)poolGeneric;
            }
            else
            {
                instance = new T();
                poolGeneric = instance;
                poolGeneric.Pool = new PoolGenericInfo();
                poolGeneric.Pool.PoolInfo = poolInfo;
                poolInfo.PoolCount++;
                // Deliberately NOT subscribing to OnPoolDormant here: that delegate is never
                // unsubscribed for generic objects, so every instance ever created would be
                // kept alive by the pool forever. ClearGenericPool walks the stack instead.
            }

            SetActiveCount(poolInfo);
            poolGeneric.Pool.IsActive = true;
            poolGeneric.Pool.UseId++;
            poolGeneric.OnCreateFromPool();
            return instance;
        }

        /// <summary>
        /// Marks the instance checked out and then activates it, in that order, so ReturnAfter
        /// and ReturnWhen already work inside the instance's own OnEnable. Activating also
        /// covers a source prefab that was saved inactive.
        /// </summary>
        private void Activate(PooledObject poolObject)
        {
            poolObject.MarkCheckedOut();
            poolObject.gameObject.SetActive(true);
            poolObject.OnCreateFromPool();
        }

        /// <summary>
        /// Logs and reports whether the pool entry cannot be used for a Get.
        /// </summary>
        private bool IsInvalid(PoolInfo info)
        {
            if (info == null)
            {
                Debug.LogError("The pool information is invalid.");
                return true;
            }

            if (info.Prefab == null)
            {
                Debug.LogError("The pooled prefab has been unloaded or destroyed.");
                return true;
            }

            return false;
        }

        private void SetActiveCount(GenericPoolInfo info)
        {
            info.ActiveCount++;
            if (info.PoolCount < info.ActiveCount)
                info.PoolCount = info.ActiveCount;
        }
    }
}
