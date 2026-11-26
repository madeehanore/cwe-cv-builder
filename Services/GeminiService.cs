using System.Text;
using System.Text.Json;

namespace CWE.Services;

public class GeminiService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _config;

    public GeminiService(IHttpClientFactory httpClientFactory, IConfiguration config)
    {
        _httpClientFactory = httpClientFactory;
        _config = config;
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_config["GeminiApi:ApiKey"]);

    /// <summary>
    /// Sends the user's informal text to Gemini and asks for a professional CV-style
    /// rewrite. This is the core of Objective 1 — turning real, unpolished experience
    /// into language a recruiter recognises, without inventing anything.
    /// </summary>
    public async Task<string> EnhanceTextAsync(string rawText, string sectionContext)
    {
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return string.Empty;
        }

        var prompt =
            $"Rewrite the following {sectionContext} description so it reads as professional " +
            "CV language. Keep every factual detail exactly as given — do not invent job titles, " +
            "dates, names, or achievements that weren't mentioned. Use strong action verbs, keep it " +
            "to 1-3 concise sentences, and return ONLY the rewritten text with no preamble, no " +
            $"quotation marks, and no labels.\n\nOriginal text: \"{rawText}\"";

        return await CallGeminiAsync(prompt);
    }

    /// <summary>
    /// Writes a complete professional summary from the facts already saved in the
    /// CV — education, experience, skills. Built for people who freeze at the
    /// "describe yourself" box: the AI drafts, the user edits.
    /// </summary>
    public async Task<string> GenerateSummaryAsync(string cvFacts)
    {
        var prompt =
            "Write a professional CV summary (2-3 sentences, first person implied but WITHOUT " +
            "using the word 'I') for a job seeker based ONLY on the facts below. Do not invent " +
            "employers, dates, titles, or achievements that are not listed. Emphasise transferable " +
            "strengths and enthusiasm appropriate for an early-career candidate. Return ONLY the " +
            "summary text, no preamble, no quotation marks.\n\n" +
            $"Facts about the candidate:\n{cvFacts}";

        return await CallGeminiAsync(prompt);
    }

    /// <summary>
    /// Suggests skills worth listing, inferred from what the person has already
    /// written elsewhere in their CV. Returns a clean list, max 8 items.
    /// </summary>
    public async Task<List<string>> SuggestSkillsAsync(string cvFacts, string existingSkills)
    {
        var prompt =
            "Based on the CV content below, suggest skills this person could legitimately list " +
            "on their CV — practical skills clearly implied by their experience, education, or " +
            "projects. Do NOT suggest skills already in their list. Do NOT invent specialist " +
            "skills with no basis in the content. Mix hard and soft skills.\n\n" +
            $"Already listed (exclude these): {existingSkills}\n\n" +
            $"CV content:\n{cvFacts}\n\n" +
            "Respond with ONLY a comma-separated list of 5 to 8 skill names, nothing else. " +
            "Each skill name must be 1-3 words.";

        var raw = await CallGeminiAsync(prompt);

        return raw
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(s => s.Length is > 1 and <= 40)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(8)
            .ToList();
    }

    /// <summary>
    /// Generates three example description lines for a role, so someone staring at
    /// an empty "describe what you did" box has honest starting points to adapt.
    /// </summary>
    public async Task<List<string>> SuggestIdeasAsync(string roleTitle, string organisation, string sectionContext)
    {
        var prompt =
            $"A first-time job seeker is writing the {sectionContext} section of their CV. " +
            $"Their role was: \"{roleTitle}\"" +
            (string.IsNullOrWhiteSpace(organisation) ? "" : $" at \"{organisation}\"") + ". " +
            "Write 3 example CV description sentences describing typical, plausible responsibilities " +
            "for this kind of role. Each sentence must start with a strong action verb, be honest and " +
            "modest in scope (no invented metrics or seniority), and be under 20 words. The person " +
            "will edit these to match what they actually did.\n\n" +
            "Respond with ONLY the 3 sentences separated by newlines, no numbering, no bullets, no preamble.";

        var raw = await CallGeminiAsync(prompt);

        return raw
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => s.TrimStart('-', '*', '1', '2', '3', '.', ')', ' '))
            .Where(s => s.Length > 10)
            .Take(3)
            .ToList();
    }

    /// <summary>
    /// Sends the CV's compiled content to Gemini and asks for a realistic ATS
    /// (Applicant Tracking System) compatibility score plus specific suggestions.
    /// Returns a parsed result — never raw JSON — so the page can render it directly.
    /// </summary>
    public async Task<AtsResult> AnalyzeAtsAsync(string cvContent, string templateName, string templateNote)
    {
        var prompt =
            "You are an ATS (Applicant Tracking System) compatibility checker for CVs. " +
            "Analyse the CV content below and give it a realistic ATS-friendliness score from 0 to 100. " +
            "Consider: use of standard, recognisable section headers; presence of quantifiable achievements; " +
            "use of strong action verbs; appropriate level of detail; and any formatting risk from the layout note below. " +
            "Be honest and specific — do not default to a generic high score.\n\n" +
            $"Layout in use: {templateName}. {templateNote}\n\n" +
            $"CV content:\n{cvContent}\n\n" +
            "Respond with ONLY valid JSON, no markdown code fences, no preamble, in exactly this shape:\n" +
            "{\"score\": <integer 0-100>, \"suggestions\": [\"suggestion 1\", \"suggestion 2\", \"suggestion 3\", \"suggestion 4\"]}";

        var rawText = await CallGeminiAsync(prompt);
        return ParseAtsResponse(rawText);
    }

    /// <summary>
    /// Shared low-level Gemini call. Every failure mode a user can realistically
    /// hit — missing key, no network, timeout, API error — surfaces as an
    /// InvalidOperationException with a friendly message, which the page handlers
    /// already know how to display without crashing.
    /// </summary>
    private async Task<string> CallGeminiAsync(string prompt)
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException(
                "The AI features aren't set up yet — the site owner needs to add a Gemini API key. " +
                "Everything else on this page still works normally.");
        }

        var apiKey = _config["GeminiApi:ApiKey"];
        var endpoint = _config["GeminiApi:Endpoint"];

        var requestBody = new
        {
            contents = new[]
            {
                new { parts = new[] { new { text = prompt } } }
            }
        };

        var client = _httpClientFactory.CreateClient("GeminiApi");
        using var content = new StringContent(JsonSerializer.Serialize(requestBody), Encoding.UTF8, "application/json");
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = content };
        request.Headers.Add("x-goog-api-key", apiKey);

        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request);
        }
        catch (HttpRequestException)
        {
            throw new InvalidOperationException("Couldn't reach the AI service — check your internet connection and try again.");
        }
        catch (TaskCanceledException)
        {
            throw new InvalidOperationException("The AI service took too long to respond. Give it a moment and try again.");
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var status = (int)response.StatusCode;
                var friendly = status switch
                {
                    401 or 403 => "The AI service rejected the API key — the site owner needs to check it.",
                    429 => "The AI service is a bit busy right now (rate limit reached). Wait a few seconds and try again.",
                    >= 500 => "The AI service is having a moment on its end. Try again shortly.",
                    _ => $"The AI service returned an unexpected error ({status}). Try again shortly."
                };
                throw new InvalidOperationException(friendly);
            }

            await using var stream = await response.Content.ReadAsStreamAsync();
            using var doc = await JsonDocument.ParseAsync(stream);

            try
            {
                var text = doc.RootElement
                    .GetProperty("candidates")[0]
                    .GetProperty("content")
                    .GetProperty("parts")[0]
                    .GetProperty("text")
                    .GetString();

                return (text ?? string.Empty).Trim().Trim('"');
            }
            catch (Exception e) when (e is KeyNotFoundException or IndexOutOfRangeException or InvalidOperationException)
            {
                throw new InvalidOperationException("The AI's response wasn't in the expected format. Try running it again.");
            }
        }
    }

    private static AtsResult ParseAtsResponse(string rawText)
    {
        // Gemini sometimes wraps JSON in ```json fences despite instructions not to.
        var cleaned = rawText.Trim();
        if (cleaned.StartsWith("```"))
        {
            var firstNewline = cleaned.IndexOf('\n');
            var lastFence = cleaned.LastIndexOf("```");
            if (firstNewline > -1 && lastFence > firstNewline)
            {
                cleaned = cleaned[(firstNewline + 1)..lastFence].Trim();
            }
        }

        try
        {
            using var parsed = JsonDocument.Parse(cleaned);
            var root = parsed.RootElement;
            var score = root.GetProperty("score").GetInt32();
            var suggestions = root.GetProperty("suggestions")
                .EnumerateArray()
                .Select(s => s.GetString() ?? "")
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .ToList();

            return new AtsResult(Math.Clamp(score, 0, 100), suggestions);
        }
        catch (Exception)
        {
            throw new InvalidOperationException("The AI's response wasn't in the expected format. Try running the check again.");
        }
    }

    public record AtsResult(int Score, List<string> Suggestions);
}
