using UnityEngine;
using System;

public static class WavUtility
{
    public static AudioClip ToAudioClip(byte[] fileBytes, string clipName = "audio")
    {
        int channels = fileBytes[22];
        int frequency = BitConverter.ToInt32(fileBytes, 24);
        int pos = 12 + 8 + BitConverter.ToInt32(fileBytes, 16) + 8;
        int dataSize = BitConverter.ToInt32(fileBytes, pos - 4);

        float[] data = new float[dataSize / 2];
        for (int i = 0; i < dataSize / 2; i++)
        {
            data[i] = BitConverter.ToInt16(fileBytes, pos + i * 2) / 32768.0f;
        }

        AudioClip clip = AudioClip.Create(clipName, data.Length, channels, frequency, false);
        clip.SetData(data, 0);
        return clip;
    }
}