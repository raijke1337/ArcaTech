using UnityEngine;

using UnityEngine.UI;


namespace Arcatech.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Image))]
    public sealed class UISpriteAnimator : MonoBehaviour
    {
        [SerializeField] private Image target;
        [SerializeField] private Sprite[] frames;

        [SerializeField, Min(1f)] private float fps = 12f;

        [SerializeField] private bool loop = true;
        [SerializeField] private bool playOnEnable = true;

        private float _elapsed;
        private bool _playing;

        private void Awake()
        {
            if (!target)
                target = GetComponent<Image>();
        }

        private void OnEnable()
        {
            if (playOnEnable)
                Play();
        }

        private void OnDisable()
        {
            Stop();
        }

        public void Play()
        {
            _elapsed = 0f;
            _playing = frames != null && frames.Length > 0;

            if (_playing)
                target.sprite = frames[0];
        }

        public void Stop()
        {
            _playing = false;
        }

        private void Update()
        {
            if (!_playing) return;

            _elapsed += Time.unscaledDeltaTime;

            int frame = Mathf.FloorToInt(_elapsed * fps);

            if (loop)
            {
                frame %= frames.Length;
            }
            else if (frame >= frames.Length)
            {
                target.sprite = frames[frames.Length - 1];
                Stop();
                return;
            }

            target.sprite = frames[frame];
        }
    }
}