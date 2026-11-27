namespace AutoMute.Core
{
    public interface IAudioController
    {
        bool IsAvailable { get; }
        bool GetMute();
        void SetMute(bool muted);
        float GetVolume();
        void SetVolume(float level);
        AudioEndpointInfo GetDefaultEndpoint();
    }

    public interface ISystemStateProvider
    {
        SystemSnapshot CaptureSnapshot();
    }
}
