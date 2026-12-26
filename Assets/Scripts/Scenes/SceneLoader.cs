using System;
using System.Collections;
using Arcatech.Managers;
using Arcatech.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Arcatech.Scenes
{
    public enum SceneLoadState { Init, Resource, SceneEnable, LoadProgress, Done }

    public sealed class SceneLoader : GenericLazySingleton<SceneLoader>
    {
        [SerializeField] private LoadingScreenView view;
        [Header("Transition")]
        [SerializeField, Min(0f)] private float showDelay = 0.25f;
        [SerializeField, Min(0f)] private float readyDelay = 0.1f;
        public bool IsLoading { get; private set; }
        
        private void OnValidate()
        {
            if (!view) view = GetComponentInChildren<LoadingScreenView>(true);
        }

        private void Awake()
        {
            view.disableOnOutComplete = true;
            view.Hide();
        }

        public bool Load(SceneContainer level) => level && Load(level.SceneLoaderIndex, level);

        public bool Load(int index) => Load(index, DataManager.Instance.GetSceneContainer(index));

        private bool Load(int index, SceneContainer level)
        {
            if (IsLoading) return false;
            if (!isActiveAndEnabled || !view || view.gameObject == gameObject)
            {
                Debug.LogError("SceneLoader must be active with a separate LoadingScreenView object.", this);
                return false;
            }
            if (!Application.CanStreamedLevelBeLoaded(index))
            {
                Debug.LogError($"Scene not found: {index}", this);
                return false;
            }
            IsLoading = true;
            StartCoroutine(LoadRoutine(index, level));
            return true;
        }

        private IEnumerator LoadRoutine(int index, SceneContainer level)
        {
            AsyncOperation operation = null;
            try
            {
                view.Show(level);
                yield return null;
                if (showDelay > 0f) yield return new WaitForSecondsRealtime(showDelay);
                view.SetStatus(SceneLoadState.Resource);
                operation = SceneManager.LoadSceneAsync(index, LoadSceneMode.Single);
                if (operation == null)
                {
                    Debug.LogError($"Failed to load scene: {index}", this);
                    yield break;
                }
                operation.allowSceneActivation = false;
                while (operation.progress < 0.9f)
                {
                    view.SetProgress(operation.progress / 0.9f * 0.85f);
                    yield return null;
                }
                view.SetProgress(0.85f);
                view.SetStatus(SceneLoadState.SceneEnable);
                yield return null;
                operation.allowSceneActivation = true;
                yield return operation;
                view.SetProgress(0.95f);
                view.SetStatus(SceneLoadState.LoadProgress);
                yield return null;
                yield return null;

                view.SetProgress(1f);
                while (!view.IsProgressComplete)
                    yield return null;

                view.SetStatus(SceneLoadState.Done);
                if (readyDelay > 0f)
                    yield return new WaitForSecondsRealtime(readyDelay);

                view.disableOnOutComplete = true;
                view.Hide();
                while (view && view.gameObject.activeInHierarchy)
                    yield return null;
            }
            finally
            {
               
                IsLoading = false;
            }
        }
    }
}
