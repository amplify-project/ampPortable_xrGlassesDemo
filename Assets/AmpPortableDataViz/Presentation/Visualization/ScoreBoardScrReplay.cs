using AmpPortableDataViz.Core;
using UnityEngine;

namespace AmpPortableDataViz.Presentation.Visualization
{
    [DisallowMultipleComponent]
    public sealed class ScoreBoardScrReplay : MonoBehaviour
    {
        [SerializeField] private SensorStreamCoordinator sensorStream;
        [SerializeField] private Renderer scoreBoard;
        [SerializeField] private Texture2D baselineScore;
        [SerializeField] private Texture2D pulseScore;
        [SerializeField] private bool logImageChanges;

        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        private MaterialPropertyBlock _properties;
        private Texture2D _shownScore;

        private void Awake()
        {
            _properties = new MaterialPropertyBlock();
        }

        private void LateUpdate()
        {
            if (sensorStream == null || scoreBoard == null || baselineScore == null || pulseScore == null)
            {
                return;
            }

            // Read the same selected frame as the mesh, before its adaptive gain and smoothing.
            var source = sensorStream.SelectedSource;
            bool hasSample = source != null && source.HasLatestFrame;
            AudienceSignalSample sample = hasSample ? source.LatestFrame.Payload : default;
            bool hasScrPulse = hasSample && sample.PhysioEncoding == PhysioMetricsEncoding.ZScore &&
                sample.SkinConductanceResponseFrequencyStdDev > 0f;
            Texture2D nextScore = hasScrPulse ? pulseScore : baselineScore;
            if (nextScore == _shownScore)
            {
                return;
            }

            scoreBoard.GetPropertyBlock(_properties);
            _properties.SetTexture(BaseMap, nextScore);
            scoreBoard.SetPropertyBlock(_properties);
            _shownScore = nextScore;

            if (logImageChanges && hasSample)
            {
                Debug.Log($"ScoreBoardScrReplay[{sample.DeviceId}] SCR z={sample.SkinConductanceResponseFrequencyStdDev:F1}, HR z={sample.HeartRateStdDev:F1}, showing {nextScore.name}.", this);
            }
        }
    }
}
