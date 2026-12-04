using AmpPortableDataViz.Core;
using UnityEngine;

namespace AmpPortableDataViz.Presentation.Visualization
{
    [DisallowMultipleComponent]
    public sealed class ScoreBoardScrMotion : MonoBehaviour
    {
        [SerializeField] private SensorStreamCoordinator sensorStream;
        [SerializeField] private Renderer scoreBoard;
        [SerializeField] private Texture2D comparisonAtlas;
        [SerializeField] private Shader motionShader;
        [SerializeField, Min(0f)] private float defaultAccentThreshold;

        // Each tile contains both methods at the same instant. Tile 0 is the shared resting state.
        private const int AtlasColumns = 4;
        private const int AtlasRows = 9;
        private const int MotionFrames = 33;
        private const int FramesPerSecond = 20;
        private const float MotionDuration = MotionFrames / (float)FramesPerSecond;
        private const float QuietFramesPerSecond = 8f;
        private const float ElevatedAccentThreshold = 1.5f;
        private static readonly int RestTile = Shader.PropertyToID("_RestTile");
        private static readonly int QuietTile = Shader.PropertyToID("_QuietTile");
        private static readonly int PulseTile = Shader.PropertyToID("_PulseTile");
        private static readonly int PulseMix = Shader.PropertyToID("_PulseMix");
        private static readonly int PulseStrength = Shader.PropertyToID("_PulseStrength");
        private static readonly int Reduction = Shader.PropertyToID("_Reduction");
        private static readonly int RimScale = Shader.PropertyToID("_RimScale");

        private Material _originalMaterial;
        private Material _motionMaterial;
        private Vector3 _originalPosition;
        private Vector3 _originalScale;
        private string _activeSensor;
        private float _accentThreshold;
        private bool _accentArmed;
        private bool _hasScrSample;
        private float _currentScrZ;
        private float? _lastAccentScrZ;
        private float _smoothedDrive;
        private double _motionStart = double.NegativeInfinity;

        private void Awake()
        {
            _accentThreshold = defaultAccentThreshold;
        }

        private void OnEnable()
        {
            if (sensorStream == null || scoreBoard == null || comparisonAtlas == null || motionShader == null)
            {
                Debug.LogWarning("Assign the sensor coordinator, board renderer, atlas and shader for the SCR membrane.", this);
                enabled = false;
                return;
            }

            _originalMaterial = scoreBoard.sharedMaterial;
            _motionMaterial = new Material(motionShader);
            _motionMaterial.SetTexture("_Atlas", comparisonAtlas);
            _motionMaterial.SetVector(RestTile, GetTileTransform(0));
            _motionMaterial.SetVector(QuietTile, GetTileTransform(0));
            _motionMaterial.SetVector(PulseTile, GetTileTransform(0));
            // Match accent strength across the two timing conditions.
            _motionMaterial.SetFloat(PulseStrength, 1f);
            scoreBoard.sharedMaterial = _motionMaterial;

            // Leave room above the wider comparison for the existing sensor label.
            _originalPosition = scoreBoard.transform.localPosition;
            _originalScale = scoreBoard.transform.localScale;
            float tileAspect = (comparisonAtlas.width / (float)AtlasColumns) /
                (comparisonAtlas.height / (float)AtlasRows);
            scoreBoard.transform.localPosition = _originalPosition + Vector3.down * (_originalScale.y * 0.09f);
            scoreBoard.transform.localScale = new Vector3(
                _originalScale.y * tileAspect, _originalScale.y, _originalScale.z);

            _activeSensor = null;
            ResetAccent();
            _smoothedDrive = 0f;
        }

        private void LateUpdate()
        {
            // Use the mesh's selected source before its visual smoothing and amplification.
            var source = sensorStream.SelectedSource;
            bool hasSample = source != null && source.HasLatestFrame;
            AudienceSignalSample sample = hasSample ? source.LatestFrame.Payload : default;
            if (_activeSensor != sample.DeviceId)
            {
                _activeSensor = sample.DeviceId;
                ResetAccent();
                _smoothedDrive = 0f;
            }

            _hasScrSample = hasSample && sample.PhysioEncoding == PhysioMetricsEncoding.ZScore;
            _currentScrZ = _hasScrSample ? sample.SkinConductanceResponseFrequencyStdDev : 0f;
            float targetDrive = Mathf.Clamp(_currentScrZ / 2f, -1f, 1f);
            double now = Time.unscaledTimeAsDouble;

            // Require a return to the reference before another accent can fire.
            if (_hasScrSample && _currentScrZ <= 0f)
                _accentArmed = true;
            if (_accentArmed && _hasScrSample && _currentScrZ > _accentThreshold)
            {
                _accentArmed = false;
                _motionStart = now;
                _lastAccentScrZ = _currentScrZ;
                Debug.Log($"ScoreBoardScrMotion[{sample.DeviceId}] accent at SCR z={_currentScrZ:F3}, threshold={_accentThreshold:F1}.", this);
            }
            if (!_hasScrSample || _currentScrZ < 0f)
                _motionStart = double.NegativeInfinity;

            float driveBlend = 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime);
            _smoothedDrive = Mathf.Lerp(_smoothedDrive, targetDrive, driveBlend);

            int quietFrame = (int)(now * QuietFramesPerSecond % MotionFrames);
            float pulseAge = (float)(now - _motionStart);
            bool playingPulse = pulseAge < MotionDuration;
            int pulseFrame = playingPulse ? 1 + Mathf.Min(MotionFrames - 1, (int)(pulseAge * FramesPerSecond)) : 0;
            float pulseMix = playingPulse ? Mathf.Clamp01(Mathf.Min(pulseAge / 0.12f, (MotionDuration - pulseAge) / 0.23f)) : 0f;

            _motionMaterial.SetVector(QuietTile, GetTileTransform(1 + quietFrame));
            _motionMaterial.SetVector(PulseTile, GetTileTransform(pulseFrame));
            _motionMaterial.SetFloat(PulseMix, pulseMix);
            _motionMaterial.SetFloat(Reduction, Mathf.Max(0f, -_smoothedDrive));
            _motionMaterial.SetFloat(RimScale, 1f + 0.11f * _smoothedDrive);
        }

        private void ResetAccent()
        {
            _accentArmed = false;
            _lastAccentScrZ = null;
            _motionStart = double.NegativeInfinity;
        }

#if UNITY_EDITOR
        private void OnGUI()
        {
            // Mouse clicks in Game view are already bound to the RayNeo visualization toggle.
            var input = Event.current;
            if (input.type == EventType.KeyDown)
            {
                switch (input.keyCode)
                {
                    case KeyCode.Alpha1:
                        SetAccentThreshold(0f);
                        input.Use();
                        break;
                    case KeyCode.Alpha2:
                        SetAccentThreshold(ElevatedAccentThreshold);
                        input.Use();
                        break;
                }
            }

            GUILayout.BeginArea(new Rect(12f, 12f, 295f, 102f), GUI.skin.box);
            GUILayout.Label($"Shared SCR trigger  > {_accentThreshold:+0.0;0.0;0} z");
            GUILayout.Label("[1] Above 0 z     [2] Above +1.5 z");
            GUILayout.Label(_hasScrSample ? $"Current SCR  {_currentScrZ:+0.000;-0.000;0.000} z" : "Waiting for SCR replay");
            if (_lastAccentScrZ.HasValue)
                GUILayout.Label($"Last accent  {_lastAccentScrZ.Value:+0.000} z");
            else if (_hasScrSample && !_accentArmed)
                GUILayout.Label("Waiting for the next rise.");
            GUILayout.EndArea();
        }

        private void SetAccentThreshold(float threshold)
        {
            if (_accentThreshold == threshold)
                return;
            _accentThreshold = threshold;
            ResetAccent();
        }
#endif

        private Vector4 GetTileTransform(int tile)
        {
            int column = tile % AtlasColumns;
            int rowFromBottom = AtlasRows - 1 - tile / AtlasColumns;
            float texelX = 1f / comparisonAtlas.width;
            float texelY = 1f / comparisonAtlas.height;
            return new Vector4(
                1f / AtlasColumns - texelX, 1f / AtlasRows - texelY,
                column / (float)AtlasColumns + 0.5f * texelX,
                rowFromBottom / (float)AtlasRows + 0.5f * texelY);
        }

        private void OnDisable()
        {
            if (_motionMaterial == null)
            {
                return;
            }

            if (scoreBoard != null)
            {
                scoreBoard.transform.localPosition = _originalPosition;
                scoreBoard.transform.localScale = _originalScale;
                scoreBoard.sharedMaterial = _originalMaterial;
            }
            Destroy(_motionMaterial);
            _motionMaterial = null;
        }
    }
}
