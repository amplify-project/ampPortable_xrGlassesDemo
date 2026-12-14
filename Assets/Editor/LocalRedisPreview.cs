using AmpPortableDataViz.Presentation.Sources;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

internal static class LocalRedisPreview
{
    private const string ConnectMenu = "AMPLIFY/Local Redis Preview/Connect to Test Feed";

    [MenuItem(ConnectMenu, true)]
    private static bool CanConnect()
    {
        return EditorApplication.isPlaying && Object.FindObjectOfType<RedisEndpointPrompt>() != null;
    }

    [MenuItem(ConnectMenu)]
    private static void Connect()
    {
        var prompt = Object.FindObjectOfType<RedisEndpointPrompt>();
        if (prompt == null)
            return;

        var fields = new SerializedObject(prompt);
        var host = fields.FindProperty("hostInput").objectReferenceValue as TMP_InputField;
        var port = fields.FindProperty("portInput").objectReferenceValue as TMP_InputField;
        var confirm = fields.FindProperty("confirmButton").objectReferenceValue as Button;
        if (host == null || port == null || confirm == null)
        {
            Debug.LogError("The scene's Redis endpoint prompt is missing its Unity UI references.", prompt);
            return;
        }

        host.SetTextWithoutNotify("127.0.0.1");
        port.SetTextWithoutNotify("16379");
        confirm.onClick.Invoke();
    }
}
