namespace DummyAgent.Core.Orchestration;

/// <summary>
/// Incrementally extracts the "response" field content from streaming JSON.
/// Handles JSON like: {"response": "text here", "suggestions": [...]}
/// </summary>
internal class JsonResponseStreamParser
{
    private readonly System.Text.StringBuilder _buffer = new();
    private bool _foundResponseStart;
    private bool _inResponseValue;
    private bool _completed;

    /// <summary>
    /// Process a chunk of JSON and return any new response text to stream.
    /// </summary>
    public string ProcessChunk(string chunk)
    {
        if (_completed)
            return string.Empty;

        _buffer.Append(chunk);
        var result = new System.Text.StringBuilder();
        var content = _buffer.ToString();

        // Look for the start of the response value
        if (!_foundResponseStart)
        {
            var responseKeyIndex = content.IndexOf("\"response\"", StringComparison.OrdinalIgnoreCase);
            if (responseKeyIndex < 0)
                return string.Empty;

            // Find the colon after "response"
            var colonIndex = content.IndexOf(':', responseKeyIndex + 10);
            if (colonIndex < 0)
                return string.Empty;

            // Find the opening quote of the value
            var openQuoteIndex = content.IndexOf('"', colonIndex + 1);
            if (openQuoteIndex < 0)
                return string.Empty;

            _foundResponseStart = true;
            _inResponseValue = true;

            // Remove everything up to and including the opening quote
            _buffer.Clear();
            _buffer.Append(content[(openQuoteIndex + 1)..]);
            content = _buffer.ToString();
        }

        if (_inResponseValue)
        {
            // Scan for the closing quote (handling escaped quotes)
            var i = 0;
            while (i < content.Length)
            {
                if (content[i] == '\\' && i + 1 < content.Length)
                {
                    // Handle escape sequences
                    var escaped = content[i + 1] switch
                    {
                        'n' => "\n",
                        'r' => "\r",
                        't' => "\t",
                        '"' => "\"",
                        '\\' => "\\",
                        _ => content[(i + 1)..(i + 2)]
                    };
                    result.Append(escaped);
                    i += 2;
                }
                else if (content[i] == '"')
                {
                    // End of response value
                    _inResponseValue = false;
                    _completed = true;
                    _buffer.Clear();
                    _buffer.Append(content[(i + 1)..]);
                    break;
                }
                else
                {
                    result.Append(content[i]);
                    i++;
                }
            }

            // If still in response value, clear buffer up to last processed char
            if (_inResponseValue)
            {
                _buffer.Clear();
            }
        }

        return result.ToString();
    }
}
