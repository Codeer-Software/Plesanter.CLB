# Extras.Server の Azure.AI.OpenAI 依存と OpenAI パッケージの版ズレ（AITextAnalyzerField が実行時例外になる）

対応担当への引き継ぎメモ。2026-09-15 に Pleasanter 連携デモ（`Work/`）で発見し、ホスト側の csproj で回避済み。根本対応は `Codeer.LowCode.Blazor.Extras.Server`（NuGet ライブラリ）側。

## 症状

AITextAnalyzerField（Extras の AI 文書取込）でファイルまたはテキストを解析すると、画面には「AI analysis failed. Retrying may succeed.」だけが出て、サーバーログに次の例外が残る。

```
System.MissingMethodException: Method not found:
  'System.Collections.Generic.IDictionary`2<System.String,System.BinaryData> OpenAI.Chat.ChatCompletionOptions.get_SerializedAdditionalRawData()'.
   at Azure.AI.OpenAI.Chat.AzureChatClient.PostfixSwapMaxTokens(ChatCompletionOptions& options)
   at Azure.AI.OpenAI.Chat.AzureChatClient.CompleteChatAsync(IEnumerable`1 messages, ChatCompletionOptions options, CancellationToken cancellationToken)
   at Codeer.LowCode.Blazor.Extras.Server.AI.AITextAnalyzeService.DocumentAnalysisByText(...)
   at Codeer.LowCode.Blazor.Extras.Server.AI.AITextAnalyzeService.TextToDataAsync(...)
```

- 同じホストで AIChatField（`IChatClient` 経由の会話。RawDataAccessAgent / 独自 Agent）は動いていた。`AzureChatClient.PostfixSwapMaxTokens` は `MaxOutputTokenCount` を指定した呼び出しで内部 API を触るため、それを指定する `AITextAnalyzeService` の経路だけで顕在化していると考えられる（未検証。要確認）
- リトライしても直らない（版ズレなので毎回失敗する）

## 原因

`Azure.AI.OpenAI 2.1.0` は `OpenAI 2.1.0` に対してビルドされており、`OpenAI 2.2` 以降で `ChatCompletionOptions.SerializedAdditionalRawData` が無くなった。Extras.Server の依存宣言がこの 2 つを両立しない組み合わせにしている。

| パッケージ | 依存宣言（nuspec で確認） |
|---|---|
| Codeer.LowCode.Blazor.Extras.Server 0.11.0 | Azure.AI.OpenAI **2.1.0** / Microsoft.Extensions.AI 10.7.0 |
| Codeer.LowCode.Blazor.Extras.Server 0.12.0 | Azure.AI.OpenAI **2.1.0** / Microsoft.Extensions.AI 10.7.0 / Microsoft.Extensions.AI.OpenAI 10.7.0 |
| Microsoft.Extensions.AI.OpenAI 10.7.0 | OpenAI **2.11.0** |
| Microsoft.Extensions.AI.OpenAI 10.8.x | OpenAI 2.12.0 |
| Microsoft.Extensions.AI.OpenAI 10.9.0 | OpenAI [2.12.0, 2.13.0) |
| Microsoft.Extensions.AI.OpenAI 10.10.0 | OpenAI **2.13.0** |
| Azure.AI.OpenAI（安定版） | 2.0.0 / 2.1.0 のみ。以降は 2.2.0-beta 〜 2.9.0-beta.1 のベータだけ |
| Azure.AI.OpenAI 2.9.0-beta.1 | OpenAI 2.9.1 / Azure.Core 1.51.1 |

Extras.Server 0.12.0 が Microsoft.Extensions.AI.OpenAI 10.7.0 以上を要求 → OpenAI は 2.11.0 以上に解決 → Azure.AI.OpenAI 2.1.0 と同居して実行時に壊れる。**Starter（Codeer.LowCode.Blazor.Starter main の `Source/Hosts/Cookie/LowCodeApp.Server`：Extras.Server 0.12.0 + Microsoft.Extensions.AI.OpenAI 10.7.0）の組み合わせでも同じ状態**になっている（実機確認は Work 側の 0.11.0 + 10.10.0 の組み合わせのみ。Starter そのままの再現は担当側で確認してほしい）。

## 再現手順

1. Starter（Cookie ホスト）をビルドし、`appsettings.Development.json` の `AISettings` に Azure OpenAI の `OpenAIEndPoint` / `OpenAIKey` / `ChatModel` を設定する（Document Intelligence は不要）
2. 任意のモジュールに `AITextAnalyzerFieldDesign` を置き、画面の「Text」ボタンから適当な文章を貼って解析する
3. 「AI analysis failed」になり、サーバーログに上記の `MissingMethodException` が出る
4. 確認用に `Source/LowCodeApp.Server/obj/project.assets.json` で `Azure.AI.OpenAI/2.1.0` と `OpenAI/2.11.0`（以上）が同居していることを見る

## 対応案

### A. ホスト（Starter テンプレート）側で回避する — 1 行で済むがベータ依存

Server の csproj に Azure.AI.OpenAI を明示して上書きする。Work ではこれで解消し、AITextAnalyzerField のファイル / テキスト取込と AIChatField の両方が動くことを確認した。

```xml
<PackageReference Include="Microsoft.Extensions.AI.OpenAI" Version="10.10.0" />
<!-- Extras.Server が引く Azure.AI.OpenAI 2.1.0 は OpenAI 2.2 以降と組み合わせると実行時に MissingMethodException になるため、OpenAI 2.9 以降向けの版に上げる -->
<PackageReference Include="Azure.AI.OpenAI" Version="2.9.0-beta.1" />
```

- 難点: Azure.AI.OpenAI の安定版が 2.1.0 で止まっているため、テンプレートにベータ版の依存が入る
- Extras.Server を使わないホスト（WinForms / WPF 等）には影響しない

### B. Extras.Server 側で直す — 根本対応（推奨）

1. **Azure.AI.OpenAI の依存を上げる**: Extras.Server の Azure.AI.OpenAI を `2.9.0-beta.1`（OpenAI 2.9 以降向け）にする。ホストは何も変えずに済むが、ライブラリがベータに依存する
2. **Azure.AI.OpenAI をやめる**: `OpenAIClient`（OpenAI パッケージ）に Azure の v1 互換エンドポイントを指す。安定版だけで完結し、この種の版ズレが構造的に消える

   ```csharp
   // AISettings.OpenAIEndPoint = https://<resource>.openai.azure.com/
   var options = new OpenAIClientOptions { Endpoint = new Uri(settings.OpenAIEndPoint.TrimEnd('/') + "/openai/v1") };
   var client = new OpenAIClient(new ApiKeyCredential(settings.OpenAIKey), options);   // API キーは Bearer で通る
   var chat = client.GetChatClient(settings.ChatModel);                                // デプロイ名を model に渡す
   ```

   - Azure OpenAI の `/openai/v1` は API キー（Authorization: Bearer）でそのまま使えることを、Work の RAG 検索（Responses API `/openai/v1/responses`）と vision OCR で確認済み
   - `AISettings` の項目（`OpenAIEndPoint` / `OpenAIKey` / `ChatModel`）はそのまま使える。`OpenAIEndPoint` に既に `/openai/v1` が含まれる場合の扱いだけ決める
   - Entra ID（キーレス）認証を使う経路があるなら、その分だけ Azure.Identity のトークンを Bearer に載せる実装が必要
   - `PostfixSwapMaxTokens` 相当（`max_tokens` → `max_completion_tokens` の差し替え）は v1 エンドポイントでは不要

案 B-2 を採ると Starter 側の回避（案 A）は不要になる。B-1 を採る場合も Starter の csproj は触らなくてよいが、Extras.Server のリリースまでの間は案 A で回避する。

## 直したあとの確認

- Starter（Cookie）で `AITextAnalyzerField` の「Text」貼り付け → フィールドに値が入る（例外が出ない）
- `AIChatField`（RawDataAccess）で 1 往復できる
- `obj/project.assets.json` に Azure.AI.OpenAI 2.1.0 が残っていないこと（B-2 なら Azure.AI.OpenAI 自体が無いこと）
- Work（`C:\GitHub\Plesanter.CLB\Work`）の `Source/LowCodeApp.Server/LowCodeApp.Server.csproj` に入れた回避（案 A の 1 行）は、Extras.Server 側が直ったら外す

## 参考（Work 側の状況）

- 発見時のデモ: `Work/DesignProjects/Project/design/Modules/Invoice/`（請求書 AI 取込）。設計メモは `Work/DesignProjects/Project/docs/pleasanter-integration.md`「請求書 AI 取込」節
- 回避を入れた場所: `Work/Source/LowCodeApp.Server/LowCodeApp.Server.csproj`（Azure.AI.OpenAI 2.9.0-beta.1 を明示）
- ログ: `AITextAnalyzeController` は例外を「AI analysis failed. Retrying may succeed.」に丸めるので、原因は必ずサーバーログで見る（Work では `ILogger` で元の例外を出すようにしてある。Starter 側も同じにしておくと調査が早い）
