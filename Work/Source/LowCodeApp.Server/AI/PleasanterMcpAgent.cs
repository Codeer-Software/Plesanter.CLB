using Codeer.LowCode.Blazor.Extras.Server.AI.Chat;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Client;
using System.Collections.Concurrent;
using System.Text;

namespace LowCodeApp.Server.AI
{
    /// <summary>
    /// Pleasanter の MCP サーバー (/mcp) が出すツール (サイト・レコード・ビュー・ユーザーの取得/作成/更新/削除) を LLM に渡して会話する AIChat Agent。
    /// AIChatField のデザインの Agent に "PleasanterMcp" と書くと使われる (対応表は <see cref="AIChatAgentTable"/>)。
    /// LLM は <see cref="IChatClient"/> 抽象 (Azure OpenAI 等。AISettings)。MCP は ModelContextProtocol の HttpClientTransport (Streamable HTTP + X-API-Key)。
    /// 会話の履歴は ConversationId ごとにプロセス内に持つ (ユーザーの発言と最終的な返事だけ。ツール呼び出しの生データは次の発言に持ち越さない)。
    /// 補足文書 (サイトの一覧・列の意味など) は AIChatField の DocumentFolder が指すデザインプロジェクトの Resources/{folder}/*.md|*.txt を system プロンプトに入れる。
    /// </summary>
    public sealed class PleasanterMcpAgent : IAIChatAgent
    {
        const int MaxHistoryMessages = 40;
        const int MaxToolIterations = 20;

        readonly Func<IChatClient> _chatClientFactory;
        readonly PleasanterMcpSettings _settings;
        readonly Codeer.LowCode.Blazor.Extras.Server.AI.AISettings _aiSettings;
        readonly Func<string, IReadOnlyList<AIChatDocument>> _documents;
        readonly AIFunction? _searchTool;
        static readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(60) };
        readonly ConcurrentDictionary<string, List<ChatMessage>> _conversations = new();
        readonly SemaphoreSlim _mcpLock = new(1, 1);
        McpClient? _mcp;
        IList<McpClientTool>? _tools;
        //Pleasanter の MCP サーバーが resource として出す仕様書 (view-json / item-fields / paging 等)。system プロンプトに入れて、ツールの引数の作り方を LLM に教える
        string _specs = string.Empty;

        public PleasanterMcpAgent(Func<IChatClient> chatClientFactory, PleasanterMcpSettings settings, Codeer.LowCode.Blazor.Extras.Server.AI.AISettings aiSettings, Func<string, IReadOnlyList<AIChatDocument>> documents)
        {
            _chatClientFactory = chatClientFactory;
            _settings = settings;
            _aiSettings = aiSettings;
            _documents = documents;
            _searchTool = CreateSearchTool();
        }

        //Pleasanter の AI連携 (RAG) が OpenAI Vector Store に同期したレコード本文を意味検索するツール。UseRag が true で VectorStoreId が設定されているときだけ付く
        AIFunction? CreateSearchTool()
        {
            if (!_settings.UseRag || string.IsNullOrWhiteSpace(_settings.VectorStoreId) || string.IsNullOrWhiteSpace(_aiSettings.OpenAIEndPoint) || string.IsNullOrWhiteSpace(_aiSettings.OpenAIKey)) return null;
            return AIFunctionFactory.Create(SearchKnowledgeAsync, "SearchPleasanterKnowledge",
                "Pleasanter のレコード本文 (備考・コメント・説明などの文章) を意味検索する (RAG)。「〜について過去にどう対応したか」「〜と書かれている設備・発注はあるか」のように、文章の内容から探す質問に使う。" +
                "結果は関連度順の抜粋。各抜粋の先頭のファイル名 pleasanter-<テナント>-<サイトID>-<連携ID>-result-<レコードID>.md からサイトとレコードが分かる。条件や数値で絞る・集計するときは GetItems を使う。");
        }

        async Task<string> SearchKnowledgeAsync(
            [System.ComponentModel.Description("探したい内容 (自然文でよい。例: ベルトの異音への対応)")] string query,
            CancellationToken cancellationToken)
        {
            //Azure OpenAI は vector_stores/{id}/search を出していない (404) ので、Responses API の file_search ツールで検索し、取れた抜粋 (file_search_call.results) を返す
            var url = $"{_aiSettings.OpenAIEndPoint.TrimEnd('/')}/openai/v1/responses";
            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Headers.Add("api-key", _aiSettings.OpenAIKey);
            request.Content = System.Net.Http.Json.JsonContent.Create(new
            {
                model = _aiSettings.ChatModel,
                input = $"次の内容に関係するレコードを検索してください (回答は不要。検索だけ): {query}",
                tools = new object[] { new { type = "file_search", vector_store_ids = new[] { _settings.VectorStoreId }, max_num_results = 8 } },
                include = new[] { "file_search_call.results" },
            });
            using var response = await _http.SendAsync(request, cancellationToken);
            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode) return $"検索に失敗しました (HTTP {(int)response.StatusCode}): {json}";

            using var doc = System.Text.Json.JsonDocument.Parse(json);
            var sb = new StringBuilder();
            var seen = new HashSet<string>();
            if (doc.RootElement.TryGetProperty("output", out var output))
            {
                foreach (var item in output.EnumerateArray())
                {
                    if (!item.TryGetProperty("type", out var type) || type.GetString() != "file_search_call") continue;
                    if (!item.TryGetProperty("results", out var results) || results.ValueKind != System.Text.Json.JsonValueKind.Array) continue;
                    foreach (var r in results.EnumerateArray())
                    {
                        var filename = r.TryGetProperty("filename", out var f) ? f.GetString() ?? "" : "";
                        var text = r.TryGetProperty("text", out var t) ? t.GetString() ?? "" : "";
                        if (!seen.Add(filename + "\n" + text)) continue;
                        var score = r.TryGetProperty("score", out var s) && s.ValueKind == System.Text.Json.JsonValueKind.Number ? s.GetDouble() : 0;
                        if (text.Length > 2000) text = text[..2000] + "\n(以下略)";
                        sb.AppendLine($"--- {filename} (関連度 {score:F3})");
                        sb.AppendLine(text);
                    }
                }
            }
            return sb.Length == 0 ? "該当する内容は見つかりませんでした。" : sb.ToString();
        }

        public async Task<AIChatReply> ReplyAsync(AIChatAgentRequest request, IAIChatProgress progress, CancellationToken cancellationToken)
        {
            progress.Report("Pleasanter の MCP サーバーに接続しています…");
            var tools = await GetToolsAsync(cancellationToken);

            var history = _conversations.GetOrAdd(request.ConversationId ?? string.Empty, _ => []);
            var messages = new List<ChatMessage> { new(ChatRole.System, BuildSystemPrompt(request)) };
            lock (history) messages.AddRange(history);
            var userMessage = new ChatMessage(ChatRole.User, request.Message);
            messages.Add(userMessage);

            //ツール呼び出しのループは FunctionInvokingChatClient に任せる。FunctionInvoker を差し替えて進捗を画面に出す
            var client = _chatClientFactory().AsBuilder().UseFunctionInvocation(configure: c =>
            {
                c.MaximumIterationsPerRequest = MaxToolIterations;
                c.IncludeDetailedErrors = true;
                c.FunctionInvoker = async (context, ct) =>
                {
                    progress.Report($"Pleasanter の {context.Function.Name} を実行しています…");
                    try
                    {
                        await NormalizeViewJsonAsync(context.Function.Name, context.Arguments, ct);
                        return await context.Function.InvokeAsync(context.Arguments, ct);
                    }
                    catch (Exception e) when (e is not OperationCanceledException)
                    {
                        //MCP のセッション切れ等。次回の発言で繋ぎ直す
                        await ResetMcpAsync();
                        throw;
                    }
                };
            }).Build();

            var allTools = new List<AITool>(tools);
            if (_searchTool != null) allTools.Add(_searchTool);
            var response = await client.GetResponseAsync(messages, new ChatOptions { Tools = allTools }, cancellationToken);
            var text = response.Text;
            if (string.IsNullOrWhiteSpace(text)) text = "(返事を作れませんでした。言い換えてもう一度お試しください)";

            lock (history)
            {
                history.Add(userMessage);
                history.Add(new ChatMessage(ChatRole.Assistant, text));
                while (history.Count > MaxHistoryMessages) history.RemoveAt(0);
            }
            return AIChatReply.Markdown(text);
        }

        string BuildSystemPrompt(AIChatAgentRequest request)
        {
            var sb = new StringBuilder();
            sb.AppendLine("あなたは Pleasanter (業務データ管理ツール) のデータを扱うアシスタントです。ツールは Pleasanter の MCP サーバーが提供するもので、サイト (テーブル) とそのレコード、ビュー、ユーザーを扱えます。");
            if (!string.IsNullOrWhiteSpace(request.UserName)) sb.AppendLine($"話しているユーザー: {request.UserName}");
            sb.AppendLine();
            sb.AppendLine("ルール:");
            sb.AppendLine("- サイト ID が分からないときは GetSiteIdByTitle で調べる。レコードは GetItems で取る。");
            sb.AppendLine("- GetItems / GetUsers の viewJson は必ず CreateViewJson ツールで作った文字列をそのまま渡す。自分で JSON を組み立てない (列名の変換や値の形式が違うと Invalid json data になる)。絞り込みが不要なら viewJson は空文字でよい。");
            sb.AppendLine("- 件数・合計・比較はツールが返した実データから計算する。取れていない数値を推測で作らない。");
            sb.AppendLine("- 1 回の GetItems は最大 200 件。それ以上あるときは offset で続きを取るか、全件でない旨を伝える。");
            sb.AppendLine("- レコードの追加・更新・削除 (AddItem / UpdateItem / DeleteItem) はユーザーが明示的に依頼したときだけ行う。実行前に対象を確認し、実行後に何をどう変えたかを報告する。");
            sb.AppendLine("- 返事は日本語の Markdown。一覧は表、手順は箇条書き。列名は Pleasanter の内部名 (ClassA 等) ではなく補足文書の表示名で書く。日時は日本時間。");
            sb.AppendLine("- ツールがエラーを返したら、その内容を短く伝えて次にできることを提案する。");
            if (_searchTool != null)
            {
                sb.AppendLine("- 備考・コメント・説明などの文章の内容から探す質問 (「〜について過去にどう対応した?」「〜と書かれたものは?」) は SearchPleasanterKnowledge (意味検索) を使う。条件・数値で絞る/集計する質問は GetItems。両方を組み合わせてよい (検索で見つけたレコード ID を GetItem で詳しく取る等)。検索結果を使ったときは、根拠になったレコード (タイトルと URL) を返事に添える。");
            }
            if (!string.IsNullOrEmpty(_specs))
            {
                sb.AppendLine();
                sb.AppendLine("Pleasanter MCP の仕様書 (サーバーが提供。ツールの引数はこれに従う):");
                sb.AppendLine(_specs);
            }
            var docs = string.IsNullOrWhiteSpace(request.DocumentFolder) ? [] : _documents(request.DocumentFolder);
            if (docs.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("補足文書 (このアプリのサイト一覧と列の意味。ここに書かれたサイト ID・列名を優先して使う):");
                foreach (var doc in docs)
                {
                    sb.AppendLine();
                    sb.AppendLine($"## {doc.Name}");
                    sb.AppendLine(doc.Text);
                }
            }
            return sb.ToString();
        }

        //MCP クライアントは 1 つを使い回す (Pleasanter 側が Mcp-Session-Id でセッションを持つ)。失敗したら捨てて次回繋ぎ直す
        async Task<IList<McpClientTool>> GetToolsAsync(CancellationToken cancellationToken)
        {
            await _mcpLock.WaitAsync(cancellationToken);
            try
            {
                if (_mcp != null && _tools != null) return _tools;
                var transport = new HttpClientTransport(new HttpClientTransportOptions
                {
                    Endpoint = new Uri(_settings.Url),
                    Name = "Pleasanter",
                    AdditionalHeaders = new Dictionary<string, string> { ["X-API-Key"] = _settings.ApiKey },
                });
                var mcp = await McpClient.CreateAsync(transport, new McpClientOptions
                {
                    ClientInfo = new ModelContextProtocol.Protocol.Implementation { Name = "LowCodeApp", Version = "1.0" }
                }, cancellationToken: cancellationToken);
                try
                {
                    _tools = await mcp.ListToolsAsync(cancellationToken: cancellationToken);
                    _specs = await ReadSpecsAsync(mcp, cancellationToken);
                }
                catch
                {
                    await mcp.DisposeAsync();
                    throw;
                }
                _mcp = mcp;
                return _tools;
            }
            finally
            {
                _mcpLock.Release();
            }
        }

        //LLM は指示しても GetItems / GetUsers の viewJson を自分で組み立てがち (CreateViewJson の引数の形 = 小文字始まりのキー + 表示名) で、そのまま渡すと Pleasanter が "Invalid json data" を返す。
        //その形だったら、こちらで CreateViewJson ツールを呼んで正しい View 文字列に置き換える (CreateViewJson の出力 = 大文字始まりのキー + 内部名ならそのまま)
        static readonly HashSet<string> CreateViewJsonParameters = new(StringComparer.Ordinal)
        {
            "incomplete", "own", "nearCompletionTime", "delay", "overdue", "search",
            "columnFilterHash", "columnFilterSearchTypes", "columnFilterNegatives", "columnSorterHash", "gridColumns", "apiGetMailAddresses",
        };

        async Task NormalizeViewJsonAsync(string functionName, AIFunctionArguments arguments, CancellationToken cancellationToken)
        {
            if (functionName is not ("GetItems" or "GetUsers")) return;
            if (!arguments.TryGetValue("viewJson", out var raw)) return;
            var viewJson = raw switch
            {
                string s => s,
                System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.String } e => e.GetString(),
                System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.Object } e => e.GetRawText(),
                _ => null,
            };
            if (string.IsNullOrWhiteSpace(viewJson)) return;

            System.Text.Json.JsonDocument doc;
            try { doc = System.Text.Json.JsonDocument.Parse(viewJson); }
            catch { return; }
            using (doc)
            {
                if (doc.RootElement.ValueKind != System.Text.Json.JsonValueKind.Object) return;
                var properties = doc.RootElement.EnumerateObject().ToList();
                if (properties.Count == 0 || !properties.All(p => CreateViewJsonParameters.Contains(p.Name))) return;

                var mcp = _mcp;
                if (mcp == null) return;
                var args = new Dictionary<string, object?>();
                foreach (var p in properties) args[p.Name] = p.Value.Clone();
                if (arguments.TryGetValue("siteId", out var siteId) && siteId != null) args["siteId"] = siteId;

                var result = await mcp.CallToolAsync("CreateViewJson", args, cancellationToken: cancellationToken);
                if (result.IsError == true) return;
                var text = string.Join("", result.Content.OfType<ModelContextProtocol.Protocol.TextContentBlock>().Select(e => e.Text));
                try
                {
                    using var created = System.Text.Json.JsonDocument.Parse(text);
                    if (created.RootElement.TryGetProperty("View", out var view) && view.ValueKind == System.Text.Json.JsonValueKind.String)
                        arguments["viewJson"] = view.GetString();
                }
                catch { }
            }
        }

        //サーバーの resource (仕様書) を全部読んで 1 つの文字列にする。resource は任意機能なので失敗しても空で続ける
        static async Task<string> ReadSpecsAsync(McpClient mcp, CancellationToken cancellationToken)
        {
            const int maxLengthPerSpec = 8000;
            var sb = new StringBuilder();
            try
            {
                var uris = new List<(string Name, string Uri)>();
                foreach (var r in await mcp.ListResourcesAsync(cancellationToken: cancellationToken)) uris.Add((r.Name, r.Uri));
                foreach (var t in await mcp.ListResourceTemplatesAsync(cancellationToken: cancellationToken))
                    if (!t.UriTemplate.Contains('{')) uris.Add((t.Name, t.UriTemplate));
                foreach (var (name, uri) in uris.DistinctBy(e => e.Uri))
                {
                    var result = await mcp.ReadResourceAsync(uri, cancellationToken: cancellationToken);
                    var text = string.Join("\n", result.Contents.OfType<ModelContextProtocol.Protocol.TextResourceContents>().Select(e => e.Text));
                    if (string.IsNullOrWhiteSpace(text)) continue;
                    if (text.Length > maxLengthPerSpec) text = text[..maxLengthPerSpec] + "\n(以下略)";
                    sb.AppendLine();
                    sb.AppendLine($"### {name} ({uri})");
                    sb.AppendLine(text);
                }
            }
            catch (OperationCanceledException) { throw; }
            catch { }
            return sb.ToString();
        }

        async Task ResetMcpAsync()
        {
            await _mcpLock.WaitAsync();
            try
            {
                var old = _mcp;
                _mcp = null;
                _tools = null;
                if (old != null) await old.DisposeAsync();
            }
            catch { }
            finally
            {
                _mcpLock.Release();
            }
        }
    }
}
