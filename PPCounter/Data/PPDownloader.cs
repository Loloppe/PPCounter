using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using static PPCounter.Utilities.Structs;

namespace PPCounter.Data
{
    class PPDownloader : MonoBehaviour
    {
        private const string URI_PREFIX = "https://cdn.pulselane.dev/";
        private const string ACCSABER_URL = "https://api.accsaberreloaded.com/v1/";
        private const string PP_FILE_NAME = "raw_pp.json";
        private const string CURVE_FILE_NAME = "curves.json";
        private const string ACCSABER_RANKED_MAPS = "maps/difficulties/all";
        private const int MAX_ATTEMPTS = 4;
        private const float RETRY_DELAY_SECONDS = 2f;
        private const int TIMEOUT_SECONDS = 30;

        public Action<Dictionary<string, RawPPData>> OnSSDataDownloaded;
        public Action<List<AccSaberRankedMap>> OnAccSaberDataDownloaded;
        public Action<Leaderboards> OnCurvesDownloaded;
        public Action OnError;

        public void StartDownloadingCurves()
        {
            GetCurves();
        }

        public void StartDownloadingSS()
        {
            GetRawSSPP();
        }

        public void StartDownloadingAccSaber()
        {
            GetAccSaberRankedMaps();
        }

        void GetRawSSPP()
        {
            string uri = URI_PREFIX + PP_FILE_NAME;
            StartCoroutine(MakeWebRequest(uri, OnSSDataDownloaded));
        }

        void GetAccSaberRankedMaps()
        {
            string uri = ACCSABER_URL + ACCSABER_RANKED_MAPS;
            StartCoroutine(MakeWebRequest(uri, OnAccSaberDataDownloaded));
        }

        void GetCurves()
        {
            string uri = URI_PREFIX + CURVE_FILE_NAME;
            StartCoroutine(MakeWebRequest(uri, OnCurvesDownloaded));
        }

        IEnumerator MakeWebRequest<T>(string uri, Action<T> OnDownloadComplete)
        {
            for (int attempt = 1; attempt <= MAX_ATTEMPTS; attempt++)
            {
                using (UnityWebRequest webRequest = UnityWebRequest.Get(uri))
                {
                    webRequest.timeout = TIMEOUT_SECONDS;
                    yield return webRequest.SendWebRequest();
                    if (webRequest.result == UnityWebRequest.Result.Success)
                    {
                        try
                        {
                            var json = JsonConvert.DeserializeObject<T>(webRequest.downloadHandler.text);

                            OnDownloadComplete?.Invoke(json);
                        }

                        catch (Exception e)
                        {
                            OnError?.Invoke();
                            Plugin.log.Error($"Error processing json from {uri}: {e.Message}");
                        }

                        yield break;
                    }

                    // Connection failures and server errors are usually temporary, anything else won't be fixed by retrying
                    bool canRetry = webRequest.result == UnityWebRequest.Result.ConnectionError || webRequest.responseCode >= 500;
                    if (!canRetry || attempt == MAX_ATTEMPTS)
                    {
                        OnError?.Invoke();
                        Plugin.log.Error($"Error downloading {uri} (attempt {attempt}/{MAX_ATTEMPTS}): {webRequest.error}");
                        yield break;
                    }

                    Plugin.log.Warn($"Failed to download {uri} (attempt {attempt}/{MAX_ATTEMPTS}), retrying: {webRequest.error}");
                }

                yield return new WaitForSecondsRealtime(RETRY_DELAY_SECONDS * attempt);
            }
        }
    }
}
