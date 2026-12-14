using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;

namespace AmpPortableDataViz.Presentation.Visualization
{
    public sealed class RayNeoScoreTrialView : MonoBehaviour
    {
        [SerializeField] private Renderer scoreBoard;
        [SerializeField] private Shader scoreShader;
        [SerializeField] private string serviceUrl = "http://127.0.0.1:8094";

        [Serializable]
        private sealed class Sample
        {
            public string run;
            public bool available;
            public int sample, revision, valid_for_ms, image_sample;
            public float hr_z;
            public bool pulse;
        }

        [Serializable]
        private sealed class RenderAck
        {
            public string run, kind;
            public int sample, revision;
        }

        private static readonly int Available = Shader.PropertyToID("_Available");
        private static readonly int OutlineWidth = Shader.PropertyToID("_OutlineWidth");
        private static readonly int Pulse = Shader.PropertyToID("_Pulse");
        private static readonly int Artwork = Shader.PropertyToID("_Artwork");
        private static readonly int HasArtwork = Shader.PropertyToID("_HasArtwork");

        private Material _material;
        private Material _original;
        private Texture2D _texture;
        private Sample _sample;
        private Coroutine _imageRequest;
        private int _shownImage;
        private double _validUntil;
        private RenderAck _cueAck;
        private RenderAck _imageAck;

        private void OnEnable()
        {
            if (scoreBoard == null || scoreShader == null)
                return;

            _original = scoreBoard.sharedMaterial;
            _material = new Material(scoreShader);
            scoreBoard.sharedMaterial = _material;
            RenderPipelineManager.endCameraRendering += AfterRender;
            StartCoroutine(Poll());
        }

        private void Update()
        {
            if (_sample != null && Time.realtimeSinceStartupAsDouble >= _validUntil)
                ClearSample();
        }

        private void OnDisable()
        {
            RenderPipelineManager.endCameraRendering -= AfterRender;
            StopAllCoroutines();
            _imageRequest = null;
            ClearSample();
            if (_material == null)
                return;

            if (scoreBoard != null)
                scoreBoard.sharedMaterial = _original;
            Destroy(_material);
            _material = null;
        }

        private IEnumerator Poll()
        {
            while (true)
            {
                double requestedAt = Time.realtimeSinceStartupAsDouble;
                using (var request = UnityWebRequest.Get(serviceUrl + "/rayneo/state"))
                {
                    request.timeout = 2;
                    yield return request.SendWebRequest();
                    if (request.result == UnityWebRequest.Result.Success)
                        ApplySample(ReadSample(request), requestedAt);
                }
                yield return new WaitForSecondsRealtime(0.1f);
            }
        }

        private static Sample ReadSample(UnityWebRequest request)
        {
            try
            {
                return JsonUtility.FromJson<Sample>(request.downloadHandler.text);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        private void ApplySample(Sample next, double requestedAt)
        {
            double expiry = next == null ? 0 : requestedAt + next.valid_for_ms / 1000.0;
            if (next == null || !next.available || string.IsNullOrEmpty(next.run) ||
                Time.realtimeSinceStartupAsDouble >= expiry)
            {
                ClearSample();
                return;
            }

            if (_sample == null || !Matches(_sample, next))
            {
                ClearImage();
                _material.SetFloat(Available, 1);
                _material.SetFloat(OutlineWidth, 0.5f + Mathf.Clamp(next.hr_z, -2, 2) / 12f);
                _material.SetFloat(Pulse, next.pulse ? 1 : 0);
                _cueAck = NewAck(next, next.sample, "cue");
            }
            _sample = next;
            _validUntil = expiry;
            if (next.image_sample > 0 && next.image_sample != _shownImage && _imageRequest == null)
                _imageRequest = StartCoroutine(LoadImage(next));
        }

        private IEnumerator LoadImage(Sample expected)
        {
            string query = $"?run={UnityWebRequest.EscapeURL(expected.run)}&sample={expected.image_sample}" +
                           $"&revision={expected.revision}";
            Texture2D texture = null;
            try
            {
                using (var image = UnityWebRequestTexture.GetTexture(serviceUrl + "/rayneo/image" + query, true))
                {
                    image.timeout = 2;
                    yield return image.SendWebRequest();
                    if (image.result != UnityWebRequest.Result.Success)
                        yield break;
                    texture = DownloadHandlerTexture.GetContent(image);
                }

                double requestedAt = Time.realtimeSinceStartupAsDouble;
                using (var check = UnityWebRequest.Get(serviceUrl + "/rayneo/state"))
                {
                    check.timeout = 2;
                    yield return check.SendWebRequest();
                    Sample current = check.result == UnityWebRequest.Result.Success ? ReadSample(check) : null;
                    if (texture == null || _sample == null || current == null || !current.available ||
                        !Matches(_sample, expected) || !Matches(current, expected) ||
                        current.image_sample != expected.image_sample ||
                        Time.realtimeSinceStartupAsDouble >=
                            Math.Min(_validUntil, requestedAt + current.valid_for_ms / 1000.0))
                        yield break;
                }
                ClearImage();
                _texture = texture;
                texture = null;
                _material.SetTexture(Artwork, _texture);
                _material.SetFloat(HasArtwork, 1);
                _shownImage = expected.image_sample;
                _imageAck = NewAck(expected, _shownImage, "image");
            }
            finally
            {
                if (texture != null)
                    Destroy(texture);
                _imageRequest = null;
            }
        }

        private static bool Matches(Sample left, Sample right) =>
            left.run == right.run && left.revision == right.revision;

        private static RenderAck NewAck(Sample sample, int sequence, string kind) =>
            new RenderAck { run = sample.run, revision = sample.revision, sample = sequence, kind = kind };

        private void AfterRender(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game || _sample == null ||
                Time.realtimeSinceStartupAsDouble >= _validUntil || !scoreBoard.enabled ||
                !scoreBoard.gameObject.activeInHierarchy ||
                (camera.cullingMask & (1 << scoreBoard.gameObject.layer)) == 0 ||
                (_cueAck == null && _imageAck == null))
                return;

            if (!GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(camera), scoreBoard.bounds))
                return;

            if (_cueAck != null)
                StartCoroutine(PostAck(_cueAck));
            if (_imageAck != null)
                StartCoroutine(PostAck(_imageAck));
            _cueAck = _imageAck = null;
        }

        private IEnumerator PostAck(RenderAck ack)
        {
            using (var request = new UnityWebRequest(serviceUrl + "/rayneo/seen", "POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(ack)));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = 2;
                yield return request.SendWebRequest();
            }
        }

        private void ClearSample()
        {
            _sample = null;
            _cueAck = null;
            if (_material != null)
                _material.SetFloat(Available, 0);
            ClearImage();
        }

        private void ClearImage()
        {
            _shownImage = 0;
            _imageAck = null;
            if (_material != null)
            {
                _material.SetFloat(HasArtwork, 0);
                _material.SetTexture(Artwork, null);
            }
            if (_texture != null)
                Destroy(_texture);
            _texture = null;
        }
    }
}
