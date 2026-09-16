using Codeer.LowCode.Blazor;
using Codeer.LowCode.Blazor.Extras.Server.AI;
using Codeer.LowCode.Blazor.Repository.Data;
using Codeer.LowCode.Blazor.Extras.Designs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using LowCodeApp.Server.Services;
using LowCodeApp.Server.AI;

namespace LowCodeApp.Server.Controllers
{
    //AITextAnalyzerField の受け口。ファイル (画像 / PDF) か自由テキストを AI で解析し、モジュールのフィールドに合わせた ModuleData を返す (ロジックは Extras.Server の AITextAnalyzeService)。
    //ファイルの文字起こしは既定では Azure Document Intelligence (AISettings.DocumentAnalysisEndPoint) だが、未設定のときは Azure OpenAI の vision で OCR する (AI/OpenAIVisionOcr)。
    [Authorize, AutoValidateAntiforgeryToken]
    [ApiController]
    [Route("api/ai_text_analyze")]
    public class AITextAnalyzeController : ControllerBase
    {
        readonly DataService _dataService;
        readonly ILogger<AITextAnalyzeController> _logger;

        public AITextAnalyzeController(DataService dataService, ILogger<AITextAnalyzeController> logger)
        {
            _dataService = dataService;
            _logger = logger;
        }

        public async ValueTask DisposeAsync()
            => await _dataService.DisposeAsync();

        [HttpPost("file")]
        public async Task<ModuleData> FileToDataAsync(string? moduleName, string? fieldName, string? fileName)
        {
            var memoryStream = new MemoryStream();
            await Request.Body.CopyToAsync(memoryStream);
            memoryStream.Position = 0;
            var settings = SystemConfig.Instance.AISettings;
            try
            {
                var service = new AITextAnalyzeService(settings);
                if (string.IsNullOrWhiteSpace(settings.DocumentAnalysisEndPoint) && OpenAIVisionOcr.IsAvailable(settings))
                {
                    //Document Intelligence 無し: Azure OpenAI vision で文字起こし → テキスト解析 (項目抽出) へ
                    var text = await OpenAIVisionOcr.ReadAsync(settings, fileName, memoryStream.ToArray(), HttpContext.RequestAborted);
                    _logger.LogInformation("AI OCR (Azure OpenAI vision) {FileName}: {Length} chars", fileName, text.Length);
                    return await service.TextToDataAsync(
                        _dataService.ModuleDataIO, DesignerService.GetDesignData().Modules,
                        moduleName ?? string.Empty, GetRemarks(moduleName, fieldName), text,
                        $"ファイル「{fileName}」を OCR で読み取ったテキスト (帳票の書き起こし。表は Markdown の表)");
                }
                return await service.FileToDataAsync(
                    _dataService.ModuleDataIO, DesignerService.GetDesignData().Modules,
                    moduleName ?? string.Empty, GetRemarks(moduleName, fieldName), fileName, memoryStream);
            }
            catch (Exception e)
            {
                _logger.LogError(e, "AI analysis (file) failed: {Module}.{Field} {FileName}", moduleName, fieldName, fileName);
                throw new Exception("AI analysis failed. Retrying may succeed.");
            }
        }

        [HttpPost("text")]
        public async Task<ModuleData> TextToDataAsync(string? moduleName, string? fieldName, [FromForm] string? text)
        {
            try
            {
                return await new AITextAnalyzeService(SystemConfig.Instance.AISettings).TextToDataAsync(
                    _dataService.ModuleDataIO, DesignerService.GetDesignData().Modules,
                    moduleName ?? string.Empty, GetRemarks(moduleName, fieldName), text ?? string.Empty);
            }
            catch (Exception e)
            {
                _logger.LogError(e, "AI analysis (text) failed: {Module}.{Field}", moduleName, fieldName);
                throw new Exception("AI analysis failed. Retrying may succeed.");
            }
        }

        static string GetRemarks(string? moduleName, string? fieldName)
        {
            var mod = DesignerService.GetDesignData().Modules.Find(moduleName ?? string.Empty);
            var field = mod?.Fields.FirstOrDefault(e => e.Name == fieldName) as AITextAnalyzerFieldDesign;
            if (field == null) throw LowCodeException.Create($"Invalid Field {moduleName}.{fieldName}");
            return field.Remarks;
        }
    }
}
