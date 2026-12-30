namespace wee.Ocr.Ocr;

// 识别结果 DTO：文本（已按行用 \n 连接）、行数、端到端耗时毫秒
public sealed record OcrOutcome(string Text, int LineCount, long ElapsedMs);