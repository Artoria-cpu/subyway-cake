using UnityEngine;

// Ambient music and physical impact sounds never control level time or input.
internal sealed class RushHourMusic
{
    readonly AudioSource background, doors;
    readonly RushHourTempo tempo;
    readonly AudioClip rideMusic;
    readonly AudioSource[] effects = new AudioSource[3];
    readonly AudioClip elbow, landing, trayWarning, departure, arrival, failure;
    readonly AudioClip doorClose, doorSlam, doorOpen;
    float lastTrayWarning = float.NegativeInfinity;
    bool running, paused, ending, doorsPaused;

    public RushHourMusic(GameObject owner)
    {
        background = MakeSource(owner);
        var recording = Resources.Load<AudioClip>("Ruin");
        if (recording)
        {
            var samples = new float[recording.samples * recording.channels];
            if (recording.GetData(samples, 0))
            {
                tempo = new RushHourTempo(samples, recording.channels, recording.frequency) { Speed = .92f };
                // The original recording is slightly shorter than the ride. Keep
                // the output stream alive through the arrival fade and slowdowns.
                rideMusic = AudioClip.Create(recording.name, recording.samples * 2, recording.channels,
                    recording.frequency, true, tempo.Read, tempo.Seek);
            }
            background.clip = rideMusic ? rideMusic : recording;
        }
        for (int i = 0; i < effects.Length; i++)
        {
            effects[i] = MakeSource(owner);
            effects[i].panStereo = (i - 1) * .34f;
        }
        // Source recordings and edit points are listed in Design/AudioCredits.md.
        elbow = Resources.Load<AudioClip>("Sounds/Elbow");
        landing = Resources.Load<AudioClip>("Sounds/Landing");
        trayWarning = Resources.Load<AudioClip>("Sounds/TrayAlert");
        departure = Resources.Load<AudioClip>("Sounds/Turnstile");
        arrival = Resources.Load<AudioClip>("Sounds/Arrival");
        failure = Resources.Load<AudioClip>("Sounds/CakeDrop");
        // The ride can stop and reset while the doors are still moving.
        doors = MakeSource(owner);
        doorClose = Resources.Load<AudioClip>("Sounds/DoorSlide");
        doorSlam = Resources.Load<AudioClip>("Sounds/DoorLatch");
        doorOpen = Resources.Load<AudioClip>("Sounds/DoorRelease");
    }

    public void DoorClose() => doors.PlayOneShot(doorClose);
    public void DoorSlam() => doors.PlayOneShot(doorSlam);
    public void DoorOpen() => doors.PlayOneShot(doorOpen);

    public void ResumeDoors()
    {
        if (!doorsPaused) return;
        doorsPaused = false;
        doors.UnPause();
    }

    static AudioSource MakeSource(GameObject owner)
    {
        var source = owner.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0;
        return source;
    }

    public void Update(float rushIntensity, double remaining, float volume)
    {
        if (tempo != null) tempo.Speed = Mathf.Lerp(.92f, 1.12f, rushIntensity);
        if (!running)
        {
            running = true;
            if (background.clip)
            {
                background.loop = true;
                background.Play();
            }
        }
        if (paused)
        {
            paused = false;
            background.UnPause();
            foreach (var source in effects) source.UnPause();
        }
        background.volume = volume * Mathf.Clamp01((float)remaining / 1.5f);
    }

    public void Pause()
    {
        if (doors.isPlaying)
        {
            doorsPaused = true;
            doors.Pause();
        }
        if (paused || (!running && !ending && !effects[1].isPlaying)) return;
        paused = true;
        background.Pause();
        foreach (var source in effects) source.Pause();
    }

    public void Stop()
    {
        running = paused = ending = false;
        lastTrayWarning = float.NegativeInfinity;
        background.Stop();
        if (tempo != null) tempo.Speed = .92f;
        foreach (var source in effects) source.Stop();
    }

    public void PlayDeparture(float volume)
    {
        if (volume > 0f) effects[1].PlayOneShot(departure, volume);
    }

    public void PlayArrival(float volume) => PlayEnding(arrival, volume);
    public void PlayFailure(float volume) => PlayEnding(failure, volume);

    void PlayEnding(AudioClip clip, float volume)
    {
        Stop();
        if (volume <= 0f) return;
        ending = true;
        effects[1].PlayOneShot(clip, volume);
    }

    public void ResumeEnding()
    {
        if (!ending || !paused) return;
        paused = false;
        effects[1].UnPause();
    }

    public void UpdateTrayWarning(float risk, float volume)
    {
        const float onset = .6875f; // 75% of the sensor threshold on the 20–100% warning scale.
        if (!running || paused || volume <= 0f || risk < onset) return;
        float urgency = Mathf.InverseLerp(onset, 1f, risk);
        if (Time.time - lastTrayWarning < Mathf.Lerp(.50f, .25f, urgency)) return;
        lastTrayWarning = Time.time;
        effects[1].PlayOneShot(trayWarning, volume * Mathf.Lerp(.65f, 1f, urgency));
    }

    public void PlayElbow(int side, float volume)
    {
        if (elbow && volume > 0) effects[side + 1].PlayOneShot(elbow, volume);
    }

    public void PlayLanding(int side, float volume)
    {
        if (landing && volume > 0) effects[side + 1].PlayOneShot(landing, volume);
    }

    public void Dispose()
    {
        UnityEngine.Object.Destroy(doors);
        UnityEngine.Object.Destroy(background);
        if (rideMusic) UnityEngine.Object.Destroy(rideMusic);
        foreach (var source in effects) UnityEngine.Object.Destroy(source);
    }
}
