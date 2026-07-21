namespace UniGame.Attribution.Android
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
#if UNITY_ANDROID && !UNITY_EDITOR
    using global::UnityEngine;
#endif

    public sealed class InstallReferrerData
    {
        public string Referrer { get; set; } = string.Empty;
        public long ClickTimestampSeconds { get; set; }
        public long InstallTimestampSeconds { get; set; }
        public string InstallVersion { get; set; } = string.Empty;
        public bool IsInstant { get; set; }
    }

    public readonly struct InstallReferrerClientResult
    {
        public InstallReferrerClientResult(
            AttributionProviderStatus status,
            InstallReferrerData data = null,
            string error = "")
        {
            Status = status;
            Data = data;
            Error = error ?? string.Empty;
        }

        public AttributionProviderStatus Status { get; }
        public InstallReferrerData Data { get; }
        public string Error { get; }
    }

    public interface IInstallReferrerClient
    {
        Task<InstallReferrerClientResult> GetAsync(CancellationToken cancellationToken);
    }

    public sealed class InstallReferrerClient : IInstallReferrerClient
    {
        public Task<InstallReferrerClientResult> GetAsync(CancellationToken cancellationToken)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return GetAndroidAsync(cancellationToken);
#else
            return Task.FromResult(new InstallReferrerClientResult(AttributionProviderStatus.Unsupported));
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static Task<InstallReferrerClientResult> GetAndroidAsync(CancellationToken cancellationToken)
        {
            var completion = new TaskCompletionSource<InstallReferrerClientResult>();
            var synchronizationContext = SynchronizationContext.Current;
            AndroidJavaObject client = null;

            try
            {
                using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                using var clientClass = new AndroidJavaClass("com.android.installreferrer.api.InstallReferrerClient");
                using var builder = clientClass.CallStatic<AndroidJavaObject>("newBuilder", activity);
                client = builder.Call<AndroidJavaObject>("build");

                void Complete(InstallReferrerClientResult result)
                {
                    try { client?.Call("endConnection"); }
                    catch (Exception) { }
                    client?.Dispose();
                    client = null;
                    completion.TrySetResult(result);
                }

                var listener = new InstallReferrerStateListener(responseCode =>
                {
                    synchronizationContext?.Post(_ => HandleResponse(responseCode, client, Complete), null);
                    if (synchronizationContext == null)
                        HandleResponse(responseCode, client, Complete);
                }, () => Complete(new InstallReferrerClientResult(
                    AttributionProviderStatus.RetryableFailure,
                    error: "Install Referrer service disconnected.")));

                client.Call("startConnection", listener);
                cancellationToken.Register(() => Complete(new InstallReferrerClientResult(
                    AttributionProviderStatus.RetryableFailure,
                    error: "Install Referrer request cancelled.")));
            }
            catch (Exception exception)
            {
                try { client?.Call("endConnection"); }
                catch (Exception) { }
                client?.Dispose();
                completion.TrySetResult(new InstallReferrerClientResult(
                    AttributionProviderStatus.RetryableFailure,
                    error: exception.Message));
            }

            return completion.Task;
        }

        private static void HandleResponse(
            int responseCode,
            AndroidJavaObject client,
            Action<InstallReferrerClientResult> complete)
        {
            if (responseCode != 0)
            {
                var status = responseCode is 1 or -1
                    ? AttributionProviderStatus.RetryableFailure
                    : AttributionProviderStatus.Unsupported;
                complete(new InstallReferrerClientResult(status, error: $"Install Referrer response {responseCode}."));
                return;
            }

            try
            {
                using var details = client.Call<AndroidJavaObject>("getInstallReferrer");
                complete(new InstallReferrerClientResult(
                    AttributionProviderStatus.Completed,
                    new InstallReferrerData
                    {
                        Referrer = details.Call<string>("getInstallReferrer"),
                        ClickTimestampSeconds = details.Call<long>("getReferrerClickTimestampSeconds"),
                        InstallTimestampSeconds = details.Call<long>("getInstallBeginTimestampSeconds"),
                        InstallVersion = details.Call<string>("getInstallVersion"),
                        IsInstant = details.Call<bool>("getGooglePlayInstantParam"),
                    }));
            }
            catch (Exception exception)
            {
                complete(new InstallReferrerClientResult(
                    AttributionProviderStatus.RetryableFailure,
                    error: exception.Message));
            }
        }

        private sealed class InstallReferrerStateListener : AndroidJavaProxy
        {
            private readonly Action<int> _onFinished;
            private readonly Action _onDisconnected;

            public InstallReferrerStateListener(Action<int> onFinished, Action onDisconnected)
                : base("com.android.installreferrer.api.InstallReferrerStateListener")
            {
                _onFinished = onFinished;
                _onDisconnected = onDisconnected;
            }

            public void onInstallReferrerSetupFinished(int responseCode) => _onFinished(responseCode);
            public void onInstallReferrerServiceDisconnected() => _onDisconnected();
        }
#endif
    }
}
