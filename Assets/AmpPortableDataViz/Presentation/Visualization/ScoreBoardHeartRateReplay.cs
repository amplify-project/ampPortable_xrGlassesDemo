using UnityEngine;

namespace AmpPortableDataViz.Presentation.Visualization
{
    public sealed class ScoreBoardHeartRateReplay : MonoBehaviour
    {
        [SerializeField] private bool replay = true;
        [SerializeField, Min(0.1f)] private float secondsPerSample = 3f;
        [SerializeField, Range(-2f, 2f)] private float manualHrZ;

        private Vector3 _baseScale;
        private float _elapsed;

        private void OnEnable()
        {
            _baseScale = transform.localScale;
            _elapsed = 0f;
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            // Repeat -2, 0, +2, 0 as a synthetic sequence of HR deviations.
            float sampleIndex = Mathf.Floor(_elapsed / Mathf.Max(0.1f, secondsPerSample));
            float hrZ = replay ? 2f * Mathf.PingPong(sampleIndex, 2f) - 2f : manualHrZ;

            // Scale the parent uniformly so the PNG keeps the aspect set by its loader.
            float scale = 1f + 0.2f * Mathf.Clamp(hrZ, -2f, 2f);
            transform.localScale = _baseScale * scale;
        }

        private void OnDisable()
        {
            transform.localScale = _baseScale;
        }
    }
}
