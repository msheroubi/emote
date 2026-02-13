using UnityEngine;
using UnityEngine.Networking;
using System.Collections;
using System.Text;
using System.Collections.Generic;

public class EmotionClient : MonoBehaviour
{
    public string serverUrl = "http://localhost:5000/predict";
    public Blob2D blobVisualization;

    [System.Serializable]
    public class EmotionResponse
    {
        public string text;
        public float[] logits;
        public float[] probabilities; // This is what we want
        public string prediction;
        public int prediction_id;
    }

    public void AnalyzeText(string text)
    {
        StartCoroutine(SendRequest(text));
    }

    IEnumerator SendRequest(string text)
    {
        // Construct JSON: {"text": "your text here"}
        string json = $"{{\"text\": \"{Sanitize(text)}\"}}";

        UnityWebRequest request = new UnityWebRequest(serverUrl, "POST");
        byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
        request.uploadHandler = new UploadHandlerRaw(bodyRaw);
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");

        yield return request.SendWebRequest();

        if (request.result == UnityWebRequest.Result.Success)
        {
            string jsonResponse = request.downloadHandler.text;
            Debug.Log("Server replied: " + jsonResponse);

            try
            {
                // Parse the response
                EmotionResponse response = JsonUtility.FromJson<EmotionResponse>(jsonResponse);

                // Update the Blob with the array of probabilities
                if (blobVisualization != null && response.probabilities != null)
                {
                    blobVisualization.UpdateEmotions(response.probabilities);
                    Debug.Log($"Prediction: {response.prediction}");
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError("JSON Parse Error: " + e.Message);
            }
        }
        else
        {
            Debug.LogError("Flask Error: " + request.error);
        }
    }

    string Sanitize(string input)
    {
        if (string.IsNullOrEmpty(input)) return "";
        return input.Replace("\"", "\\\"").Replace("\n", " ");
    }
}