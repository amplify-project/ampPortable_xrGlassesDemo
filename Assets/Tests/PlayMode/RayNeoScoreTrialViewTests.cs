#if UNITY_EDITOR
using System;
using System.Collections;
using AmpPortableDataViz.Presentation.Visualization;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace AmpPortableDataViz.Tests.PlayMode
{
    public sealed class RayNeoScoreTrialViewTests
    {
        [UnityTest]
        public IEnumerator ReplayControlsCuesAndRejectsAnExpiredImage()
        {
            string url = Environment.GetEnvironmentVariable("AMPLIFY_TRIAL_FIXTURE");
            if (string.IsNullOrEmpty(url))
                Assert.Ignore("Run the RayNeo trial Python fixture and set AMPLIFY_TRIAL_FIXTURE.");

            var originalHttp = PlayerSettings.insecureHttpOption;
            PlayerSettings.insecureHttpOption = InsecureHttpOption.DevelopmentOnly;
            var originalPipeline = QualitySettings.renderPipeline;
            var testPipeline = UnityEngine.Object.Instantiate(GraphicsSettings.currentRenderPipeline);
            var pipelineSettings = new SerializedObject(testPipeline);
            pipelineSettings.FindProperty("m_RenderScale").floatValue = 1;
            pipelineSettings.ApplyModifiedPropertiesWithoutUndo();
            QualitySettings.renderPipeline = testPipeline;
            var board = GameObject.CreatePrimitive(PrimitiveType.Quad);
            board.SetActive(false);
            var camera = new GameObject("Trial Test Camera", typeof(Camera)).GetComponent<Camera>();
            camera.transform.position = new Vector3(0, 0, -2);
            camera.orthographic = true;
            camera.orthographicSize = 0.65f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.enabled = false;
            var target = new RenderTexture(256, 256, 24);
            var pixels = new Texture2D(256, 256, TextureFormat.RGB24, false);
            var renderer = board.GetComponent<Renderer>();
            var view = new SerializedObject(board.AddComponent<RayNeoScoreTrialView>());
            view.FindProperty("scoreBoard").objectReferenceValue = renderer;
            view.FindProperty("scoreShader").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/RayNeoScoreTrial.shader");
            view.FindProperty("serviceUrl").stringValue = url;
            view.ApplyModifiedPropertiesWithoutUndo();
            board.SetActive(true);

            try
            {
                var material = renderer.sharedMaterial;
                Assert.AreEqual("AMPLIFY/RayNeo Score Trial", material.shader.name);
                Assert.IsTrue(material.shader.isSupported);
                string[] cases = { "low-quiet", "low-event", "high-quiet", "high-event" };
                int rightEdgeForLowHr = 0;
                for (int i = 0; i < cases.Length; i++)
                {
                    yield return SetFixture(url, cases[i]);
                    float width = i < 2 ? 1f / 3 : 2f / 3;
                    float pulse = i % 2;
                    yield return WaitFor(() => material.GetFloat("_Available") == 1 &&
                                              Mathf.Approximately(material.GetFloat("_OutlineWidth"), width) &&
                                              material.GetFloat("_Pulse") == pulse, cases[i]);
                    RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
                    var previous = RenderTexture.active;
                    RenderTexture.active = target;
                    pixels.ReadPixels(new Rect(0, 0, 256, 256), 0, 0);
                    RenderTexture.active = previous;
                    Assert.AreEqual(pulse > 0, pixels.GetPixel(128, 128).g > 0.5f, cases[i] + " pulse pixels");
                    int rightEdge = 128;
                    for (int x = 255; x > 128; --x)
                    {
                        Color pixel = pixels.GetPixel(x, 128);
                        if (pixel.r < 0.5f || pixel.b < 0.5f)
                            continue;
                        rightEdge = x;
                        break;
                    }
                    Assert.Greater(rightEdge, 128, cases[i] + " outline rendered");
                    if (i == 0)
                        rightEdgeForLowHr = rightEdge;
                    if (i >= 2)
                        Assert.Greater(rightEdge - rightEdgeForLowHr, 25, cases[i] + " outline width");
                }
                yield return WaitForFixture(url, "acknowledged");
                yield return SetFixture(url, "delay-image");
                yield return WaitForFixture(url, "download-started");
                yield return SetFixture(url, "high-quiet");
                yield return WaitFor(() => material.GetFloat("_Pulse") == 0, "pulse cleared");
                yield return new WaitForSecondsRealtime(1);
                Assert.AreEqual(0, material.GetFloat("_HasArtwork"), "Delayed pulse image reached the board.");

                yield return SetFixture(url, "image");
                yield return WaitFor(() => material.GetFloat("_HasArtwork") == 1, "fresh PNG displayed");
                yield return WaitFor(() => material.GetFloat("_Available") == 0, "feed expired", 4);
                Assert.AreEqual(0, material.GetFloat("_HasArtwork"));
                yield return SetFixture(url, "low-event");
                yield return WaitFor(() => material.GetFloat("_Available") == 1 &&
                                          material.GetFloat("_Pulse") == 1, "feed recovered");
            }
            finally
            {
                UnityEngine.Object.Destroy(board);
                UnityEngine.Object.Destroy(camera.gameObject);
                UnityEngine.Object.Destroy(target);
                UnityEngine.Object.Destroy(pixels);
                QualitySettings.renderPipeline = originalPipeline;
                UnityEngine.Object.Destroy(testPipeline);
                PlayerSettings.insecureHttpOption = originalHttp;
            }
        }

        private static IEnumerator SetFixture(string url, string action)
        {
            using var request = UnityWebRequest.Get(url + "/fixture/" + action);
            request.timeout = 2;
            yield return request.SendWebRequest();
            Assert.AreEqual(204, request.responseCode, action);
        }

        private static IEnumerator WaitForFixture(string url, string action)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 2;
            while (Time.realtimeSinceStartupAsDouble < deadline)
            {
                using var request = UnityWebRequest.Get(url + "/fixture/" + action);
                request.timeout = 1;
                yield return request.SendWebRequest();
                if (request.responseCode == 204)
                    yield break;
                yield return new WaitForSecondsRealtime(0.05f);
            }
            Assert.Fail("Fixture did not reach " + action);
        }

        private static IEnumerator WaitFor(Func<bool> condition, string phase, double timeout = 2)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + timeout;
            while (!condition() && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            Assert.IsTrue(condition(), phase);
        }
    }
}
#endif
