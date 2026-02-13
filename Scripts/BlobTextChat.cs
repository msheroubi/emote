using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Networking;
using System.Collections;
using System.Text;
using TMPro;

public class BlobTextChat : MonoBehaviour
{
    [Header("Connections")]
    // We no longer talk to the Blob directly! We talk to the Client.
    public EmotionClient emotionClient;
    public TMP_InputField inputField;
    public TextMeshProUGUI chatDisplay;

    [Header("LLM Settings")]
    public string ollamaUrl = "http://localhost:11434/api/chat";
    public string modelName = "llama3";

    [Header("AI Personality")]
    [TextArea(5, 10)]
    public string systemPrompt = "You are a helpful assistant. Keep your answers short, concise, and conversational.";

    // Internal State
    private string chatHistoryText = "";

    void Start()
    {
        inputField.onSubmit.AddListener(OnSubmitText);
        AppendToChat("System", "Ready.");
    }

    private void OnSubmitText(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;

        chatHistoryText = "";
        AppendToChat("You", text);
        inputField.text = "";
        inputField.ActivateInputField();

        StartCoroutine(ProcessInteraction(text));
    }

    IEnumerator ProcessInteraction(string userText)
    {
        // 1. Get Text Reply (From Ollama)
        StartCoroutine(GetLLMResponse(userText));

        // 2. Get Emotion Analysis (From your new Python Server)
        // We delegate this to the EmotionClient script
        if (emotionClient != null)
        {
            emotionClient.AnalyzeText(userText);
        }
        else
        {
            Debug.LogError("EmotionClient is missing! Drag it into the Inspector.");
        }

        yield return null;
    }

    IEnumerator GetLLMResponse(string userText)
    {
        string jsonPayload = $@"{{
            ""model"": ""{modelName}"",
            ""messages"": [
                {{ ""role"": ""system"", ""content"": ""{Sanitize(systemPrompt)}"" }},
                {{ ""role"": ""user"", ""content"": ""{Sanitize(userText)}"" }}
            ],
            ""stream"": false
        }}";

        using (UnityWebRequest request = CreateRequest(jsonPayload))
        {
            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                var responseText = ParseContentFromOllama(request.downloadHandler.text);
                AppendToChat("AI", responseText);
            }
            else
            {
                Debug.LogError("Ollama Error: " + request.error);
                AppendToChat("System", "Error connecting to Ollama.");
            }
        }
    }

    // NOTE: The old 'AnalyzeEmotion' function is DELETED. 
    // We don't need Ollama to guess emotions anymore because your 
    // fine-tuned DistilBERT model is much better at it.

    // -- Helpers --

    UnityWebRequest CreateRequest(string json)
    {
        var request = new UnityWebRequest(ollamaUrl, "POST");
        byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
        request.uploadHandler = new UploadHandlerRaw(bodyRaw);
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");
        return request;
    }

    void AppendToChat(string speaker, string message)
    {
        chatHistoryText += $"<b>{speaker}:</b> {message}\n\n";
        chatDisplay.text = chatHistoryText;
    }

    string ParseContentFromOllama(string jsonResponse)
    {
        string searchString = "\"content\":\"";
        int startIndex = jsonResponse.IndexOf(searchString);
        if (startIndex == -1) return "";

        startIndex += searchString.Length;
        int endIndex = jsonResponse.IndexOf("\"", startIndex);

        while (endIndex != -1 && jsonResponse[endIndex - 1] == '\\')
        {
            endIndex = jsonResponse.IndexOf("\"", endIndex + 1);
        }

        if (endIndex == -1) return "";

        string content = jsonResponse.Substring(startIndex, endIndex - startIndex);
        return content.Replace("\\n", "\n").Replace("\\\"", "\"");
    }

    string Sanitize(string input)
    {
        if (string.IsNullOrEmpty(input)) return "";
        return input.Replace("\"", "\\\"").Replace("\n", " ");
    }
}