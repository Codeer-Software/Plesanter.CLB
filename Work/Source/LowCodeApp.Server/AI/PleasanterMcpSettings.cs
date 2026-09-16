namespace LowCodeApp.Server.AI
{
    /// <summary>
    /// appsettings の "PleasanterMcp" セクション。AIChatField の Agent "PleasanterMcp" (<see cref="PleasanterMcpAgent"/>) が繋ぐ Pleasanter の MCP サーバー。
    /// Pleasanter 側は App_Data/Parameters/McpServer.json の Enabled を true にすると /mcp が開く (Streamable HTTP)。認証は Pleasanter の API キー (X-API-Key)。
    /// ApiKey は秘密情報なので appsettings.Development.json か環境変数に置く (appsettings.json には書かない)。
    /// AI がどのサイト・レコードを読み書きできるかは、この API キーを持つ Pleasanter ユーザーの権限で決まる。
    /// </summary>
    public class PleasanterMcpSettings
    {
        /// <summary>MCP エンドポイント。例: http://localhost:59803/mcp</summary>
        public string Url { get; set; } = string.Empty;

        /// <summary>Pleasanter の API キー (ユーザー設定で発行。AllowApi が必要)。</summary>
        public string ApiKey { get; set; } = string.Empty;

        /// <summary>RAG (Pleasanter の AI連携が同期した Vector Store の意味検索) を使うか。false なら MCP ツールだけ (VectorStoreId があっても検索ツールを付けない)。</summary>
        public bool UseRag { get; set; }

        /// <summary>
        /// Pleasanter の AI連携 (RAG) が同期している OpenAI Vector Store の ID (Pleasanter 側のサイト設定 > AI連携 > 接続設定の VectorStoreId と同じもの)。
        /// UseRag が true でこれが設定されていると Agent に「レコード本文の意味検索」ツール (SearchPleasanterKnowledge) が付く。検索先は AISettings の Azure OpenAI エンドポイント (/openai/v1/vector_stores/{id}/search)。空なら MCP ツールだけ。
        /// </summary>
        public string VectorStoreId { get; set; } = string.Empty;
    }
}
