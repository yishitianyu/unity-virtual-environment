using UnityEngine;

public static class CafeSound
{
    public enum Cue { Confirm, Serve, Reject, Fault, Repair, Door, Grind, Brew, Warning }

    const int Rate = 24000;
    static readonly AudioClip[] clips = new AudioClip[(int)Cue.Warning + 1];

    public static void Play(Cue cue, Vector3 position)
    {
        int index = (int)cue;
        if (!clips[index])
            clips[index] = Synthesize(cue);

        var emitter = new GameObject(clips[index].name);
        emitter.transform.position = position;
        var audio = emitter.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.clip = clips[index];
        audio.spatialBlend = 1f;
        audio.rolloffMode = AudioRolloffMode.Linear;
        audio.minDistance = 1f;
        audio.maxDistance = 5f;
        audio.dopplerLevel = 0f;
        audio.volume = 0.46f;
        audio.Play();
        Object.Destroy(emitter, audio.clip.length + 0.15f);
    }

    static AudioClip Synthesize(Cue cue)
    {
        float duration = cue switch
        {
            Cue.Confirm => 0.1f, Cue.Serve => 0.4f, Cue.Reject => 0.25f,
            Cue.Fault => 0.5f, Cue.Repair => 0.42f, Cue.Door => 0.46f,
            Cue.Grind => 0.8f, Cue.Brew => 0.92f, _ => 0.34f
        };
        var samples = new float[Mathf.RoundToInt(duration * Rate)];
        var random = new System.Random(170 + (int)cue);
        float low = 0f;
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / (float)Rate;
            float noise = (float)random.NextDouble() * 2f - 1f;
            low += 0.22f * (noise - low);
            float hiss = noise - low;
            float sample = cue switch
            {
                Cue.Confirm => Hit(t, 920f, 75f, hiss),
                Cue.Serve => Hit(t, 480f, 43f, low) + Hit(t - 0.042f, 1780f, 14f, hiss),
                Cue.Reject => 0.2f * Wave(138f - 106f * t, t) + 0.1f * Wave(273f - 212f * t, t),
                Cue.Fault => (0.34f * Wave(118f - 70f * t, t) + 0.65f * low)
                             * Mathf.Max(0f, Wave(9f, t)),
                Cue.Repair => Hit(t, 623f, 26f, noise) + Hit(t - 0.145f, 623f, 20f, noise),
                Cue.Door => Hit(t, 725f, 48f, hiss) + Hit(t - 0.21f, 113f, 23f, low),
                Cue.Grind => (0.16f * Wave(194f + 35f * t, t) + 0.43f * low + 0.16f * noise)
                             * (0.8f + 0.2f * Wave(31f, t)),
                Cue.Brew => 0.23f * hiss * (1f - t) + 0.19f * low
                            + 0.45f * (Hit(t - 0.53f, 710f, 44f, low) + Hit(t - 0.71f, 540f, 38f, low)),
                Cue.Warning => 0.29f * Wave(1040f, t) * Mathf.Max(0f, Wave(5.7f, t)),
                _ => 0f
            };
            float attack = cue == Cue.Grind || cue == Cue.Brew ? 0.06f : 0.001f;
            float fade = Mathf.Min(1f, (duration - t) / 0.04f);
            samples[i] = sample * Mathf.Min(1f, t / attack) * fade;
        }
        var clip = AudioClip.Create("Cafe " + cue, samples.Length, 1, Rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    static float Wave(float frequency, float t) => Mathf.Sin(2f * Mathf.PI * frequency * t);

    // A short contact noise followed by a damped resonance of the struck object.
    static float Hit(float t, float frequency, float decay, float noise)
    {
        if (t <= 0f) return 0f;
        float ring = 0.55f * Wave(frequency, t) + 0.17f * Wave(2.63f * frequency, t);
        return (ring + 0.29f * noise * Mathf.Exp(-145f * t)) * Mathf.Exp(-decay * t);
    }
}
