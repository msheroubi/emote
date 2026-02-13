using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Networking;
using System.Collections;
using System.Text;
using TMPro;
using Whisper; // Uses the Macoron Whisper package

public class BlobVoiceChat : MonoBehaviour
{
    [Header("Connections")]
    public Blob2D blobController;
    public TMP_InputField inputField;
    public TextMeshProUGUI chatDisplay;
    public WhisperManager whisper;  // <-- DRAG WHISPER MANAGER HERE

    [Header("LLM Settings")]
    public string ollamaUrl = "http://localhost:11434/api/chat";
    public string modelName = "llama3";

    [Header("AI Personality")]
    [TextArea(5, 10)]
    public string systemPrompt = "You are a helpful assistant. Keep your answers short, concise, and conversational.";

    [Header("Recording Visuals")]
    public Image recordingIndicator; // Optional: Drag a red circle image here to show when recording

    // Internal State
    private string chatHistoryText = "";
    private AudioClip recordingClip;
    private bool isRecording = false;
    private string micDevice;

    // 1. Add this variable at the top
    public EmotionClient emotionClient;

    [Header("Audio Output")]
    public AudioSource audioSource; // Drag an AudioSource component here
    public string ttsUrl = "http://localhost:5000/tts";

    void Start()
    {
        inputField.onSubmit.AddListener(OnSubmitText);
        AppendToChat("System", "Hold SPACE to talk.");

        // Setup Mic
        if (Microphone.devices.Length > 0)
        {
            micDevice = Microphone.devices[0];
        }
        else
        {
            AppendToChat("System", "No Microphone detected!");
        }

        if (recordingIndicator) recordingIndicator.enabled = false;
    }

    void Update()
    {
        // SPACEBAR CONTROLS
        if (Input.GetKeyDown(KeyCode.Space) && !isRecording)
        {
            StartRecording();
        }
        else if (Input.GetKeyUp(KeyCode.Space) && isRecording)
        {
            StopRecordingAndTranscribe();
        }
    }

    // --- AUDIO RECORDING ---

    void StartRecording()
    {
        if (micDevice == null) return;

        isRecording = true;
        if (recordingIndicator) recordingIndicator.enabled = true;

        // Start Unity Microphone (Loop OFF, 30s max, 16kHz is good for Whisper)
        recordingClip = Microphone.Start(micDevice, false, 30, 16000);
    }

    async void StopRecordingAndTranscribe()
    {
        if (!isRecording) return;

        isRecording = false;
        if (recordingIndicator) recordingIndicator.enabled = false;

        // Stop Mic
        int pos = Microphone.GetPosition(micDevice);
        Microphone.End(micDevice);

        // Trim the clip to actual length spoken
        float[] samples = new float[pos * recordingClip.channels];
        recordingClip.GetData(samples, 0);

        // Send to Whisper
        AppendToChat("System", "Listening...");

        var result = await whisper.GetTextAsync(samples, recordingClip.frequency, recordingClip.channels);

        if (string.IsNullOrWhiteSpace(result.Result))
        {
            AppendToChat("System", "Didn't hear anything.");
            return;
        }

        // Put text in box and send to LLM
        inputField.text = result.Result;
        OnSubmitText(result.Result);
    }

    // --- EXISTING CHAT LOGIC ---

    private void OnSubmitText(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;

        chatHistoryText = ""; // Clear One-Shot
        AppendToChat("You", text);
        inputField.text = "";

        StartCoroutine(ProcessInteraction(text));
    }

    IEnumerator ProcessInteraction(string userText)
    {
        // Start generating text response (Ollama)
        StartCoroutine(GetLLMResponse(userText));

        // Start analyzing emotion (Your Flask Server)
        if (emotionClient != null)
        {
            emotionClient.AnalyzeText(userText);
        }
        else
        {
            Debug.LogError("EmotionClient not assigned!");
        }

        yield return null;
    }

    IEnumerator Speak(string text)
    {
        // 1. Sanitize text (Remove quotes that might break JSON)
        string cleanText = text.Replace("\"", "").Replace("\n", " ");

        // 2. Create JSON payload
        string json = $"{{\"text\": \"{cleanText}\"}}";

        // 3. Setup Request
        var request = new UnityEngine.Networking.UnityWebRequest(ttsUrl, "POST");
        byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(json);
        request.uploadHandler = new UnityEngine.Networking.UploadHandlerRaw(bodyRaw);
        request.downloadHandler = new UnityEngine.Networking.DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");

        // 4. Send and Wait
        yield return request.SendWebRequest();

        if (request.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
        {
            // 5. Convert Raw Data to Audio Clip
            byte[] audioData = request.downloadHandler.data;
            AudioClip clip = WavUtility.ToAudioClip(audioData);

            // 6. Play
            audioSource.clip = clip;
            audioSource.Play();
        }
        else
        {
            Debug.LogError("TTS Server Error: " + request.error);
        }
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

                // TRIGGER AUDIO HERE
                StartCoroutine(Speak(responseText));
            }
            else
            {
                Debug.LogError("Ollama Error: " + request.error);
                AppendToChat("System", "Error connecting to Ollama.");
            }
        }
    }


    //IEnumerator AnalyzeEmotion(string userText)
    //{
    //    string analysisPrompt = "Analyze the sentiment of the user input. Reply with EXACTLY one word: JOY, ANGER, SADNESS, or NEUTRAL. Do not explain.";

    //    string jsonPayload = $@"{{
    //        ""model"": ""{modelName}"",
    //        ""messages"": [
    //            {{ ""role"": ""system"", ""content"": ""{analysisPrompt}"" }},
    //            {{ ""role"": ""user"", ""content"": ""{Sanitize(userText)}"" }}
    //        ],
    //        ""stream"": false
    //    }}";

    //    using (UnityWebRequest request = CreateRequest(jsonPayload))
    //    {
    //        yield return request.SendWebRequest();

    //        if (request.result == UnityWebRequest.Result.Success)
    //        {
    //            string rawEmotion = ParseContentFromOllama(request.downloadHandler.text);
    //            string emotion = rawEmotion.Trim().ToUpper();

    //            Debug.Log("Emotion: " + emotion);

    //            if (blobController != null)
    //            {
    //                if (emotion.Contains("JOY")) blobController.SetJoy();
    //                else if (emotion.Contains("ANGER")) blobController.SetAnger();
    //                else if (emotion.Contains("SAD")) blobController.SetSadness();
    //                else blobController.SetNeutral();
    //            }
    //        }
    //    }
    //}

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
        return jsonResponse.Substring(startIndex, endIndex - startIndex).Replace("\\n", "\n").Replace("\\\"", "\"");
    }

    string Sanitize(string input)
    {
        if (string.IsNullOrEmpty(input)) return "";
        return input.Replace("\"", "\\\"").Replace("\n", " ");
    }
}