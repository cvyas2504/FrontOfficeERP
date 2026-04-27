using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace FrontOfficeERP.Services
{
    public class WebSearchService
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<WebSearchService> _logger;

        public WebSearchService(IHttpClientFactory httpClientFactory, ILogger<WebSearchService> logger)
        {
            _httpClient = httpClientFactory.CreateClient("WebSearch");
            _httpClient.Timeout = TimeSpan.FromSeconds(25);
            _httpClient.DefaultRequestHeaders.Add("User-Agent", "FrontOfficeERP-AI/1.0");
            _logger = logger;
        }

        // ==================== MAIN SEARCH ====================
        public async Task<WebSearchResult> SearchAsync(string query, int maxResults = 5)
        {
            if (string.IsNullOrWhiteSpace(query) || query.Length < 2)
                return new WebSearchResult { Success = false, Message = "Enter at least 2 characters." };

            var result = new WebSearchResult { Success = true, Query = query.Trim() };

            try
            {
                // Fire DuckDuckGo + Wikipedia + MedlinePlus in parallel
                var ddgTask = SearchDuckDuckGoAsync(query);
                var wikiTask = SearchWikipediaWithContentAsync(query, maxResults);
                var medlineTask = SearchMedlinePlusAsync(query, maxResults);

                await Task.WhenAll(ddgTask, wikiTask, medlineTask);

                var ddgResults = await ddgTask;
                var wikiResults = await wikiTask;
                var medlineResults = await medlineTask;

                // Instant answer from DuckDuckGo (shows as main info card)
                result.InstantAnswer = ddgResults.InstantAnswer;

                // Related topics from DuckDuckGo
                result.Topics = ddgResults.Topics;

                // Wikipedia results with FULL article content
                result.Articles = wikiResults;

                // MedlinePlus medical results
                result.MedlinePlusItems = medlineResults;

                result.TotalResults = (result.InstantAnswer != null ? 1 : 0)
                    + result.Topics.Count
                    + result.Articles.Count
                    + result.MedlinePlusItems.Count;

                _logger.LogInformation("AI Search for '{Query}': {Total} results (MedlinePlus: {ML})", query, result.TotalResults, medlineResults.Count);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Search failed for '{Query}'", query);
                result.Success = false;
                result.Message = $"Search error: {ex.Message}";
            }

            return result;
        }

        // ==================== DUCKDUCKGO INSTANT ANSWER ====================
        private async Task<(WebSearchItem? InstantAnswer, List<WebSearchItem> Topics)> SearchDuckDuckGoAsync(string query)
        {
            WebSearchItem? instantAnswer = null;
            var topics = new List<WebSearchItem>();

            try
            {
                var url = $"https://api.duckduckgo.com/?q={Uri.EscapeDataString(query)}&format=json&no_html=1&skip_disambig=1";
                var response = await _httpClient.GetStringAsync(url);

                using var doc = JsonDocument.Parse(response);
                var root = doc.RootElement;

                // Instant answer (Abstract)
                if (root.TryGetProperty("Abstract", out var abstractProp)
                    && abstractProp.ValueKind == JsonValueKind.String
                    && !string.IsNullOrEmpty(abstractProp.GetString()))
                {
                    instantAnswer = new WebSearchItem
                    {
                        Title = root.TryGetProperty("Heading", out var heading) ? heading.GetString() ?? query : query,
                        Snippet = abstractProp.GetString() ?? "",
                        Source = "DuckDuckGo",
                        ItemType = "instant-answer"
                    };
                }

                // Infobox data (extra details from DuckDuckGo)
                if (root.TryGetProperty("Infobox", out var infobox) && infobox.ValueKind == JsonValueKind.Object)
                {
                    var extraDetails = new List<string>();
                    foreach (var prop in infobox.EnumerateObject().Take(8))
                    {
                        if (prop.Value.ValueKind == JsonValueKind.String)
                            extraDetails.Add($"{prop.Name}: {prop.Value.GetString()}");
                    }
                    if (extraDetails.Count > 0 && instantAnswer != null)
                        instantAnswer.ExtraDetails = extraDetails;
                }

                // Related Topics
                if (root.TryGetProperty("RelatedTopics", out var relatedTopics) && relatedTopics.ValueKind == JsonValueKind.Array)
                {
                    foreach (var topic in relatedTopics.EnumerateArray().Take(6))
                    {
                        if (topic.ValueKind != JsonValueKind.Object) continue;
                        if (!topic.TryGetProperty("Text", out var textProp)) continue;
                        var text = textProp.GetString();
                        if (string.IsNullOrEmpty(text) || text.StartsWith("More at")) continue;

                        topics.Add(new WebSearchItem
                        {
                            Title = text.Length > 80 ? text.Substring(0, 77) + "..." : text,
                            Snippet = text,
                            Source = "DuckDuckGo",
                            ItemType = "topic"
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "DuckDuckGo search failed");
            }

            return (instantAnswer, topics);
        }

        // ==================== WIKIPEDIA SEARCH WITH FULL CONTENT ====================
        private async Task<List<WebSearchItem>> SearchWikipediaWithContentAsync(string query, int max)
        {
            var items = new List<WebSearchItem>();
            try
            {
                // Step 1: Search Wikipedia for matching titles
                var searchUrl = $"https://en.wikipedia.org/w/api.php?action=opensearch&search={Uri.EscapeDataString(query)}&limit={max}&namespace=0&format=json";
                var searchResponse = await _httpClient.GetStringAsync(searchUrl);

                using var searchDoc = JsonDocument.Parse(searchResponse);
                var root = searchDoc.RootElement;

                if (root.GetArrayLength() < 4) return items;

                var titles = root[1];
                var descriptions = root[2];

                // Step 2: Fetch full article content for each title (in parallel)
                var fetchTasks = new List<Task<WebSearchItem?>>();
                for (int i = 0; i < titles.GetArrayLength() && i < max; i++)
                {
                    var title = titles[i].GetString() ?? "";
                    var desc = descriptions.GetArrayLength() > i ? (descriptions[i].GetString() ?? "") : "";
                    if (!string.IsNullOrEmpty(title))
                        fetchTasks.Add(FetchWikipediaArticleAsync(title, desc));
                }

                var results = await Task.WhenAll(fetchTasks);
                foreach (var item in results)
                {
                    if (item != null) items.Add(item);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Wikipedia search failed");
            }
            return items;
        }

        // Fetch a single Wikipedia article with full extract
        private async Task<WebSearchItem?> FetchWikipediaArticleAsync(string title, string shortDesc)
        {
            try
            {
                // Get full article extract + categories
                var url = $"https://en.wikipedia.org/w/api.php?action=query&titles={Uri.EscapeDataString(title)}&prop=extracts|categories&exintro=false&explaintext=true&cllimit=10&format=json";
                var response = await _httpClient.GetStringAsync(url);

                using var doc = JsonDocument.Parse(response);
                var pages = doc.RootElement.GetProperty("query").GetProperty("pages");

                foreach (var page in pages.EnumerateObject())
                {
                    var el = page.Value;
                    var articleTitle = el.TryGetProperty("title", out var t) ? t.GetString() ?? title : title;
                    var extract = el.TryGetProperty("extract", out var e) ? e.GetString() ?? "" : "";

                    // Extract categories
                    var categories = new List<string>();
                    if (el.TryGetProperty("categories", out var cats) && cats.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var cat in cats.EnumerateArray())
                        {
                            if (cat.TryGetProperty("title", out var catTitle))
                            {
                                var catName = catTitle.GetString()?.Replace("Category:", "").Replace("Wikipedia articles", "").Trim();
                                if (!string.IsNullOrEmpty(catName) && !catName.Contains("articles") && !catName.Contains("pages"))
                                    categories.Add(catName);
                            }
                        }
                    }

                    return new WebSearchItem
                    {
                        Title = articleTitle,
                        Snippet = shortDesc,
                        FullContent = extract,
                        Source = "Wikipedia",
                        ItemType = "article",
                        Categories = categories
                    };
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to fetch Wikipedia article '{Title}'", title);
            }
            return null;
        }

        // ==================== MEDLINEPLUS SEARCH ====================
        private async Task<List<WebSearchItem>> SearchMedlinePlusAsync(string query, int maxResults)
        {
            var items = new List<WebSearchItem>();

            try
            {
                // Search multiple MedlinePlus sections in parallel
                var searchTasks = new List<Task<List<WebSearchItem>>>
                {
                    SearchMedlinePlusHealthTopicsAsync(query, 3),
                    SearchMedlinePlusLabTestsAsync(query, 3),
                    SearchMedlinePlusDrugsAsync(query, 3),
                    SearchMedlinePlusEncyclopediaAsync(query, 2)
                };

                var allResults = await Task.WhenAll(searchTasks);

                foreach (var resultList in allResults)
                {
                    items.AddRange(resultList);
                }

                // Limit total results
                if (items.Count > maxResults + 3)
                    items = items.Take(maxResults + 3).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "MedlinePlus search failed");
            }

            return items;
        }

        // Search MedlinePlus Health Topics
        private async Task<List<WebSearchItem>> SearchMedlinePlusHealthTopicsAsync(string query, int max)
        {
            var items = new List<WebSearchItem>();
            try
            {
                // Use NLM E-Utilities to search MedlinePlus health topics
                var searchUrl = $"https://vsearch.nlm.nih.gov/vivisimo/cgi-bin/query-meta?v%3Aproject=medlineplus&query={Uri.EscapeDataString(query)}&x=0&y=0&offset=0&limit={max}&encoding=utf-8";

                // Alternative: directly search MedlinePlus via their internal search
                var url = $"https://medlineplus.gov/search.html?query={Uri.EscapeDataString(query)}&utf8=true";

                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/html"));
                request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("gzip"));
                request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("deflate"));

                var response = await _httpClient.SendAsync(request);
                response.EnsureSuccessStatusCode();

                var html = await response.Content.ReadAsStringAsync();

                // Parse search results from HTML
                // Look for anchor tags with href containing medlineplus.gov links
                var topicPattern = new Regex(
                    @"<a[^>]+href=""(https?://medlineplus\.gov/(?:ency/|health/|lab-tests/|drugsand supplements/)[^""]+)""[^>]*>([^<]+)</a>",
                    RegexOptions.IgnoreCase | RegexOptions.Compiled);

                var snippetPattern = new Regex(
                    @"<p[^>]*class=""[^""]*search-result-description[^""]*""[^>]*>([^<]+(?:<[^>]+>[^<]+)*)</p>",
                    RegexOptions.IgnoreCase | RegexOptions.Compiled);

                // Broader pattern for any result links
                var linkPattern = new Regex(
                    @"<a[^>]+href=""(https?://medlineplus\.gov/([a-z-]+)/([^""]+))""[^>]*>\s*(.+?)\s*</a>",
                    RegexOptions.IgnoreCase | RegexOptions.Compiled);

                var matches = linkPattern.Matches(html);
                var seenTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (Match match in matches)
                {
                    if (items.Count >= max) break;

                    var linkUrl = match.Groups[1].Value;
                    var section = match.Groups[2].Value;
                    var title = match.Groups[4].Value.Trim();

                    // Clean up title - remove HTML tags
                    title = Regex.Replace(title, @"<[^>]+>", "").Trim();

                    if (string.IsNullOrEmpty(title) || title.Length < 3 || seenTitles.Contains(title))
                        continue;
                    if (title.Equals("MedlinePlus", StringComparison.OrdinalIgnoreCase))
                        continue;

                    seenTitles.Add(title);

                    // Determine topic type based on section
                    var topicType = section switch
                    {
                        "lab-tests" => "Lab Test",
                        "drugs-supplements" or "drugsand supplements" => "Drug Information",
                        "ency" => "Medical Encyclopedia",
                        "health" => "Health Topic",
                        "genetics" => "Genetics",
                        "videos-and-tools" => "Videos & Tools",
                        _ => "Medical Topic"
                    };

                    // Determine icon
                    var icon = topicType switch
                    {
                        "Lab Test" => "fa-flask",
                        "Drug Information" => "fa-pills",
                        "Medical Encyclopedia" => "fa-book-medical",
                        "Health Topic" => "fa-heartbeat",
                        _ => "fa-notes-medical"
                    };

                    // Try to get full content from the topic page (limit to 2 to avoid too many requests)
                    string fullContent = "";
                    if (items.Count < 2)
                    {
                        fullContent = await FetchMedlinePlusPageContentAsync(linkUrl);
                    }

                    items.Add(new WebSearchItem
                    {
                        Title = title,
                        Snippet = $"MedlinePlus {topicType}",
                        FullContent = fullContent,
                        Url = linkUrl,
                        Source = "MedlinePlus",
                        ItemType = topicType,
                        Categories = new List<string> { topicType },
                        ExtraDetails = new List<string>
                        {
                            $"Type: {topicType}",
                            $"Source: U.S. National Library of Medicine"
                        }
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "MedlinePlus health topics search failed");
            }

            return items;
        }

        // Search MedlinePlus Lab Tests specifically
        private async Task<List<WebSearchItem>> SearchMedlinePlusLabTestsAsync(string query, int max)
        {
            var items = new List<WebSearchItem>();
            try
            {
                // Search specifically in the lab-tests section
                var url = $"https://medlineplus.gov/lab-tests.html?query={Uri.EscapeDataString(query)}";

                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/html"));

                var response = await _httpClient.SendAsync(request);
                response.EnsureSuccessStatusCode();

                var html = await response.Content.ReadAsStringAsync();

                // Find lab test links
                var labTestPattern = new Regex(
                    @"<a[^>]+href=""(https?://medlineplus\.gov/lab-tests/([^""]+))""[^>]*>([^<]+)</a>",
                    RegexOptions.IgnoreCase | RegexOptions.Compiled);

                var matches = labTestPattern.Matches(html);
                var seenTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (Match match in matches)
                {
                    if (items.Count >= max) break;

                    var linkUrl = match.Groups[1].Value;
                    var title = match.Groups[3].Value.Trim();

                    title = Regex.Replace(title, @"<[^>]+>", "").Trim();

                    if (string.IsNullOrEmpty(title) || title.Length < 3 || seenTitles.Contains(title))
                        continue;

                    seenTitles.Add(title);

                    // Fetch full content for lab test pages
                    string fullContent = await FetchMedlinePlusPageContentAsync(linkUrl);

                    // Try to extract lab test specific info (normal range, specimen, etc.)
                    var testDetails = ExtractLabTestDetails(html);

                    items.Add(new WebSearchItem
                    {
                        Title = title,
                        Snippet = "Lab Test Information",
                        FullContent = fullContent,
                        Url = linkUrl,
                        Source = "MedlinePlus",
                        ItemType = "Lab Test",
                        Categories = new List<string> { "Lab Test", "Medical Encyclopedia" },
                        ExtraDetails = testDetails
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "MedlinePlus lab tests search failed");
            }

            return items;
        }

        // Search MedlinePlus Drugs section
        private async Task<List<WebSearchItem>> SearchMedlinePlusDrugsAsync(string query, int max)
        {
            var items = new List<WebSearchItem>();
            try
            {
                var url = $"https://medlineplus.gov/drugsand supplements.html?query={Uri.EscapeDataString(query)}";

                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/html"));

                var response = await _httpClient.SendAsync(request);
                response.EnsureSuccessStatusCode();

                var html = await response.Content.ReadAsStringAsync();

                var drugPattern = new Regex(
                    @"<a[^>]+href=""(https?://medlineplus\.gov/(?:drugs-supplements|drugsand supplements)/([^""]+))""[^>]*>([^<]+)</a>",
                    RegexOptions.IgnoreCase | RegexOptions.Compiled);

                var matches = drugPattern.Matches(html);
                var seenTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (Match match in matches)
                {
                    if (items.Count >= max) break;

                    var linkUrl = match.Groups[1].Value;
                    var title = match.Groups[3].Value.Trim();

                    title = Regex.Replace(title, @"<[^>]+>", "").Trim();

                    if (string.IsNullOrEmpty(title) || title.Length < 3 || seenTitles.Contains(title))
                        continue;

                    seenTitles.Add(title);

                    // Fetch drug details
                    string fullContent = await FetchMedlinePlusPageContentAsync(linkUrl);

                    items.Add(new WebSearchItem
                    {
                        Title = title,
                        Snippet = "Drug & Supplement Information",
                        FullContent = fullContent,
                        Url = linkUrl,
                        Source = "MedlinePlus",
                        ItemType = "Drug",
                        Categories = new List<string> { "Drug Information", "Pharmacy" },
                        ExtraDetails = new List<string>
                        {
                            "Type: Drug / Supplement",
                            "Source: U.S. National Library of Medicine"
                        }
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "MedlinePlus drugs search failed");
            }

            return items;
        }

        // Search MedlinePlus Medical Encyclopedia
        private async Task<List<WebSearchItem>> SearchMedlinePlusEncyclopediaAsync(string query, int max)
        {
            var items = new List<WebSearchItem>();
            try
            {
                var url = $"https://medlineplus.gov/encyclopedia.html?query={Uri.EscapeDataString(query)}";

                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/html"));

                var response = await _httpClient.SendAsync(request);
                response.EnsureSuccessStatusCode();

                var html = await response.Content.ReadAsStringAsync();

                var encyPattern = new Regex(
                    @"<a[^>]+href=""(https?://medlineplus\.gov/ency/([^""]+))""[^>]*>([^<]+)</a>",
                    RegexOptions.IgnoreCase | RegexOptions.Compiled);

                var matches = encyPattern.Matches(html);
                var seenTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (Match match in matches)
                {
                    if (items.Count >= max) break;

                    var linkUrl = match.Groups[1].Value;
                    var title = match.Groups[3].Value.Trim();

                    title = Regex.Replace(title, @"<[^>]+>", "").Trim();

                    if (string.IsNullOrEmpty(title) || title.Length < 3 || seenTitles.Contains(title))
                        continue;

                    seenTitles.Add(title);

                    string fullContent = await FetchMedlinePlusPageContentAsync(linkUrl);

                    items.Add(new WebSearchItem
                    {
                        Title = title,
                        Snippet = "Medical Encyclopedia Article",
                        FullContent = fullContent,
                        Url = linkUrl,
                        Source = "MedlinePlus",
                        ItemType = "Encyclopedia",
                        Categories = new List<string> { "Medical Encyclopedia" },
                        ExtraDetails = new List<string>
                        {
                            "Type: Medical Encyclopedia",
                            "Source: U.S. National Library of Medicine"
                        }
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "MedlinePlus encyclopedia search failed");
            }

            return items;
        }

        // Fetch and parse content from a MedlinePlus page
        private async Task<string> FetchMedlinePlusPageContentAsync(string url)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/html"));

                var response = await _httpClient.SendAsync(request);
                response.EnsureSuccessStatusCode();

                var html = await response.Content.ReadAsStringAsync();

                // Extract main content from MedlinePlus page
                // MedlinePlus uses <main> tag or article sections
                var content = ExtractMainContent(html);

                // Clean up HTML
                content = CleanHtml(content);

                // Truncate to reasonable length
                if (content.Length > 5000)
                    content = content.Substring(0, 5000) + "...";

                return content;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to fetch MedlinePlus page content from {Url}", url);
                return "";
            }
        }

        // Extract main content from HTML
        private string ExtractMainContent(string html)
        {
            // Try to extract from <main> tag
            var mainMatch = Regex.Match(html, @"<main[^>]*>(.*?)</main>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            if (mainMatch.Success)
                return mainMatch.Groups[1].Value;

            // Try article tag
            var articleMatch = Regex.Match(html, @"<article[^>]*>(.*?)</article>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            if (articleMatch.Success)
                return articleMatch.Groups[1].Value;

            // Try content div
            var contentMatch = Regex.Match(html, @"<div[^>]*(?:id|class)=""[^""]*(?:content|article|page|main)[^""]*""[^>]*>(.*?)</div>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            if (contentMatch.Success)
                return contentMatch.Groups[1].Value;

            // Try the page-body class (MedlinePlus specific)
            var pageBodyMatch = Regex.Match(html, @"<div[^>]*class=""[^""]*page-body[^""]*""[^>]*>(.*?)</div>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            if (pageBodyMatch.Success)
                return pageBodyMatch.Groups[1].Value;

            return "";
        }

        // Clean HTML to plain text
        private string CleanHtml(string html)
        {
            if (string.IsNullOrEmpty(html)) return "";

            // Remove script and style tags with content
            var cleaned = Regex.Replace(html, @"<script[^>]*>.*?</script>", "", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            cleaned = Regex.Replace(cleaned, @"<style[^>]*>.*?</style>", "", RegexOptions.Singleline | RegexOptions.IgnoreCase);

            // Remove nav, header, footer
            cleaned = Regex.Replace(cleaned, @"<nav[^>]*>.*?</nav>", "", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            cleaned = Regex.Replace(cleaned, @"<header[^>]*>.*?</header>", "", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            cleaned = Regex.Replace(cleaned, @"<footer[^>]*>.*?</footer>", "", RegexOptions.Singleline | RegexOptions.IgnoreCase);

            // Convert <br> and </p> and </div> to newlines
            cleaned = Regex.Replace(cleaned, @"<br\s*/?>", "\n", RegexOptions.IgnoreCase);
            cleaned = Regex.Replace(cleaned, @"</(p|div|h[1-6]|li|tr)>", "\n", RegexOptions.IgnoreCase);

            // Convert list items to bullet points
            cleaned = Regex.Replace(cleaned, @"<li[^>]*>", "\n  - ", RegexOptions.IgnoreCase);

            // Convert headers to text with prefix
            cleaned = Regex.Replace(cleaned, @"<h([1-6])[^>]*>", "\n## ", RegexOptions.IgnoreCase);

            // Remove remaining HTML tags
            cleaned = Regex.Replace(cleaned, @"<[^>]+>", " ");

            // Decode HTML entities
            cleaned = System.Net.WebUtility.HtmlDecode(cleaned);

            // Remove extra whitespace but keep newlines
            cleaned = Regex.Replace(cleaned, @"[ \t]+", " ");
            cleaned = Regex.Replace(cleaned, @"\n\s*\n+", "\n\n");

            return cleaned.Trim();
        }

        // Extract lab test specific details from HTML
        private List<string> ExtractLabTestDetails(string html)
        {
            var details = new List<string>();

            // Try to find "Test Name", "What is", "Why it's done", "Normal Results", "What Abnormal Results Mean" sections
            var sectionPattern = new Regex(
                @"<h[23][^>]*>(?:What (?:is|are)|Why (?:is it|the test is)|Normal (?:Results?|Values?)|What (?:Abnormal|the test)|How (?:the test|it is)|Risks?|Before the test|During the test|After the test)[^<]*</h[23]>(.*?)(?=<h[23]|$)",
                RegexOptions.Singleline | RegexOptions.IgnoreCase);

            var matches = sectionPattern.Matches(html);
            foreach (Match match in matches)
            {
                var sectionContent = CleanHtml(match.Groups[1].Value);
                if (sectionContent.Length > 10)
                {
                    // Truncate section content
                    if (sectionContent.Length > 500)
                        sectionContent = sectionContent.Substring(0, 500) + "...";
                    details.Add(sectionContent);
                }
            }

            return details;
        }
    }

    // ==================== MODELS ====================
    public class WebSearchResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = "";
        public string Query { get; set; } = "";
        public int TotalResults { get; set; }
        public WebSearchItem? InstantAnswer { get; set; }
        public List<WebSearchItem> Topics { get; set; } = new();
        public List<WebSearchItem> Articles { get; set; } = new();
        public List<WebSearchItem> MedlinePlusItems { get; set; } = new();
    }

    public class WebSearchItem
    {
        public string Title { get; set; } = "";
        public string Snippet { get; set; } = "";
        public string FullContent { get; set; } = "";
        public string Url { get; set; } = "";
        public string Source { get; set; } = "";
        public string ItemType { get; set; } = "";
        public List<string> ExtraDetails { get; set; } = new();
        public List<string> Categories { get; set; } = new();
    }
}
