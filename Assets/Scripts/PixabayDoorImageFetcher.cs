#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

#pragma warning disable CS0649
[Serializable]
public class PixabaySearchResponse
{
    public int totalHits;
    public PixabayImageHit[] hits;
    public string error;
}

[Serializable]
public class PixabayImageHit
{
    public long id;
    public string user;
    public string pageURL;
    public string largeImageURL;
    public string webformatURL;
}
#pragma warning restore CS0649

public class PixabayDoorImageFetcher : EditorWindow
{
    const string KeyPref = "PixabayApiKey";
    const string LicenseUrl = "https://pixabay.com/service/license-summary/";
    const int MaximumImagesPerCategory = 200;

    struct FetchSummary
    {
        public int downloaded;
        public int alreadyPresent;
    }

    static readonly HttpClient http = CreateClient();

    string apiKey = "";
    string categories = "forest, ocean, city night, desert, mountains";
    int imagesPerCategory = 20;
    bool busy;
    string statusMessage;
    MessageType statusType = MessageType.Info;

    [MenuItem("Tools/Pixabay Door Image Fetcher")]
    static void Open() => GetWindow<PixabayDoorImageFetcher>("Pixabay Images");

    static HttpClient CreateClient()
    {
        var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("CMPM169Final-PixabayDoorImageFetcher/1.0");
        return client;
    }

    void OnEnable()
    {
        apiKey = EditorPrefs.GetString(KeyPref, "");
    }

    void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "Enter your Pixabay API key. It is stored in this computer's Unity Editor preferences, not in the project. Downloads are saved under Assets/Resources/DoorImages/Pixabay.",
            MessageType.Info);

        using (new EditorGUI.DisabledScope(busy))
        {
            EditorGUI.BeginChangeCheck();
            apiKey = EditorGUILayout.PasswordField("API Key", apiKey);
            if (EditorGUI.EndChangeCheck())
            {
                EditorPrefs.SetString(KeyPref, apiKey);
            }

            categories = EditorGUILayout.TextField("Search terms", categories);
            imagesPerCategory = EditorGUILayout.IntSlider(
                "Images per search", imagesPerCategory, 1, MaximumImagesPerCategory);
        }

        using (new EditorGUI.DisabledScope(
                   busy || string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(categories)))
        {
            if (GUILayout.Button("Search and Download"))
            {
                Run();
            }
        }

        if (!string.IsNullOrEmpty(statusMessage))
        {
            EditorGUILayout.HelpBox(statusMessage, statusType);
        }
    }

    async void Run()
    {
        busy = true;
        statusMessage = "Searching Pixabay...";
        statusType = MessageType.Info;
        try
        {
            string[] queries = categories
                .Split(',')
                .Select(term => term.Trim())
                .Where(term => term.Length > 0 && Slug(term).Length > 0)
                .GroupBy(Slug)
                .Select(group => group.First())
                .ToArray();

            if (queries.Length == 0)
            {
                throw new InvalidOperationException("Enter at least one valid search term.");
            }

            string rootDirectory = Path.Combine(
                Application.dataPath, "Resources", "DoorImages", "Pixabay");
            Directory.CreateDirectory(rootDirectory);
            File.WriteAllLines(
                Path.Combine(rootDirectory, "categories.txt"),
                queries.Select(Slug).Distinct().ToArray());

            int totalDownloaded = 0;
            int totalAlreadyPresent = 0;
            for (int i = 0; i < queries.Length; i++)
            {
                FetchSummary summary = await FetchCategory(queries[i], i, queries.Length);
                totalDownloaded += summary.downloaded;
                totalAlreadyPresent += summary.alreadyPresent;
            }

            if (totalDownloaded == 0 && totalAlreadyPresent == 0)
            {
                statusMessage = "Pixabay returned no usable images. Check your API key and search terms.";
                statusType = MessageType.Warning;
            }
            else
            {
                statusMessage = "Downloaded " + totalDownloaded + " new images and reused "
                    + totalAlreadyPresent + " existing images. Source details are in each category's credits.txt.";
                statusType = MessageType.Info;
            }
        }
        catch (Exception exception)
        {
            statusMessage = exception.Message;
            if (!string.IsNullOrEmpty(apiKey))
            {
                statusMessage = statusMessage.Replace(apiKey, "[hidden]");
            }

            statusType = MessageType.Error;
            Debug.LogError(statusMessage);
        }
        finally
        {
            busy = false;
            EditorUtility.ClearProgressBar();
            AssetDatabase.Refresh();
            Repaint();
        }
    }

    async Task<FetchSummary> FetchCategory(string query, int queryIndex, int queryCount)
    {
        string directory = Path.Combine(
            Application.dataPath, "Resources", "DoorImages", "Pixabay", Slug(query));
        Directory.CreateDirectory(directory);

        var credits = new StringBuilder();
        credits.AppendLine("File\tCreator\tPixabay page URL\tLicense information");
        var savedIds = new HashSet<long>();
        int downloaded = 0;
        int alreadyPresent = 0;
        int processed = 0;
        int perPage = Mathf.Clamp(imagesPerCategory, 3, MaximumImagesPerCategory);

        for (int page = 1; processed < imagesPerCategory; page++)
        {
            PixabaySearchResponse result = await Search(query, page, perPage);
            if (result.hits == null || result.hits.Length == 0)
            {
                break;
            }

            foreach (PixabayImageHit hit in result.hits)
            {
                if (processed >= imagesPerCategory)
                {
                    break;
                }

                if (hit == null || hit.id <= 0 || !savedIds.Add(hit.id))
                {
                    continue;
                }

                string imageUrl = !string.IsNullOrEmpty(hit.largeImageURL)
                    ? hit.largeImageURL
                    : hit.webformatURL;
                if (string.IsNullOrEmpty(imageUrl))
                {
                    continue;
                }

                string fileName = "pixabay_" + hit.id + ".jpg";
                string filePath = Path.Combine(directory, fileName);
                if (!File.Exists(filePath) || new FileInfo(filePath).Length == 0)
                {
                    using (HttpResponseMessage response = await http.GetAsync(imageUrl))
                    {
                        response.EnsureSuccessStatusCode();
                        byte[] imageBytes = await response.Content.ReadAsByteArrayAsync();
                        if (imageBytes.Length == 0)
                        {
                            throw new InvalidOperationException(
                                "Pixabay returned an empty image for search term '" + query + "'.");
                        }

                        File.WriteAllBytes(filePath, imageBytes);
                    }

                    downloaded++;
                }
                else
                {
                    alreadyPresent++;
                }

                credits.AppendLine(ToTsv(
                    fileName,
                    hit.user,
                    hit.pageURL,
                    "Pixabay Content License: " + LicenseUrl));
                processed++;
                EditorUtility.DisplayProgressBar(
                    "Pixabay",
                    query + " " + processed + "/" + imagesPerCategory,
                    (queryIndex + (float)processed / imagesPerCategory) / queryCount);
                await Task.Delay(100);
            }

            if (page * perPage >= result.totalHits)
            {
                break;
            }
        }

        File.WriteAllText(Path.Combine(directory, "credits.txt"), credits.ToString());
        return new FetchSummary
        {
            downloaded = downloaded,
            alreadyPresent = alreadyPresent
        };
    }

    async Task<PixabaySearchResponse> Search(string query, int page, int perPage)
    {
        string url = "https://pixabay.com/api/?key=" + Uri.EscapeDataString(apiKey.Trim())
            + "&q=" + Uri.EscapeDataString(query)
            + "&image_type=photo&orientation=horizontal&safesearch=true"
            + "&per_page=" + perPage
            + "&page=" + page;

        using (HttpResponseMessage response = await http.GetAsync(url))
        {
            string body = await response.Content.ReadAsStringAsync();
            PixabaySearchResponse result = null;
            if (!string.IsNullOrWhiteSpace(body)
                && body.TrimStart().StartsWith("{", StringComparison.Ordinal))
            {
                try
                {
                    result = JsonUtility.FromJson<PixabaySearchResponse>(body);
                }
                catch (ArgumentException exception)
                {
                    if (response.IsSuccessStatusCode)
                    {
                        throw new InvalidOperationException(
                            "Pixabay returned an invalid search response for '" + query + "'.",
                            exception);
                    }
                }
            }

            if (!response.IsSuccessStatusCode)
            {
                string details = result != null && !string.IsNullOrEmpty(result.error)
                    ? result.error
                    : "HTTP " + (int)response.StatusCode + " " + response.ReasonPhrase;
                throw new InvalidOperationException("Pixabay request failed for '" + query + "': " + details);
            }

            if (result == null)
            {
                throw new InvalidOperationException(
                    "Pixabay returned an empty or invalid search response for '" + query + "'.");
            }

            if (!string.IsNullOrEmpty(result.error))
            {
                throw new InvalidOperationException("Pixabay API error: " + result.error);
            }

            return result;
        }
    }

    static string ToTsv(params string[] values)
    {
        return string.Join("\t", values.Select(value =>
            (value ?? "").Replace("\t", " ").Replace("\r", " ").Replace("\n", " ")));
    }

    static string Slug(string query)
    {
        return Regex.Replace(query.ToLowerInvariant(), "[^a-z0-9]+", "_").Trim('_');
    }
}

class DoorImagePostprocessor : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Resources/DoorImages/Pixabay/"))
        {
            return;
        }

        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Sprite;
        importer.mipmapEnabled = false;
        importer.maxTextureSize = 1024;
    }
}
#endif
