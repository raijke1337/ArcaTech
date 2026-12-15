using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Arcatech.Managers
{
    public class HitstopPlayer : GenericLazySingleton<HitstopPlayer>
    {
        private readonly Dictionary<object, float> _requests = new();
        private Coroutine _routine;
        private float _savedTimeScale;
        private float _savedFixedDt;

        public void BeginSlowMotion(object owner, float speedFraction)
        {
            if (_requests.Count == 0)
            {
                _savedTimeScale = Time.timeScale;
                _savedFixedDt = Time.fixedDeltaTime;
            }
            _requests[owner] = Mathf.Clamp(speedFraction, 0.001f, 1f);
            ApplySpeed();
        }

        public void EndSlowMotion(object owner)
        {
            if (_requests.Remove(owner)) ApplySpeed();
        }

        private void ApplySpeed()
        {
            float factor = 1;
            foreach (float request in _requests.Values) factor = Mathf.Min(factor, request);
            Time.timeScale = _savedTimeScale * factor;
            Time.fixedDeltaTime = _savedFixedDt * factor;
        }

        public void PlayHitstop(float realtime, float speedFraction)
        {
            if (_routine != null) StopCoroutine(_routine);
            BeginSlowMotion(this, speedFraction);
            _routine = StartCoroutine(Routine(realtime));
        }

        public void StopHitstop()
        {
            if (_routine != null) StopCoroutine(_routine);
            _routine = null;
            EndSlowMotion(this);
        }

        private IEnumerator Routine(float realtime)
        {
            yield return new WaitForSecondsRealtime(realtime);
            _routine = null;
            EndSlowMotion(this);
        }

        private void OnDisable()
        {
            StopHitstop();
            if (_requests.Count == 0) return;
            _requests.Clear();
            ApplySpeed();
        }
    }
}
