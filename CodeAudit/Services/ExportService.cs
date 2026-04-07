using System;
using System.IO;
using System.Text;
using CodeAudit.Models;
using Newtonsoft.Json;

namespace CodeAudit.Services
{
    public static class ExportService
    {
        public static void ExportJson(AuditResult result, string filePath)
        {
            var export = new
            {
                Language = result.Language,
                Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                Verdict = result.Verdict,
                Halstead = new
                {
                    n1 = result.Halstead.n1,
                    n2 = result.Halstead.n2,
                    N1 = result.Halstead.N1,
                    N2 = result.Halstead.N2,
                    n = result.Halstead.n,
                    N = result.Halstead.N,
                    V = Math.Round(result.Halstead.V, 2),
                    D = Math.Round(result.Halstead.D, 2),
                    E = Math.Round(result.Halstead.E, 2),
                    T_seconds = Math.Round(result.Halstead.T, 2),
                    B = Math.Round(result.Halstead.B, 4),
                    Operators = result.Halstead.Operators,
                    Operands = result.Halstead.Operands
                },
                McCabe = new
                {
                    Nodes = result.McCabe.Nodes,
                    Edges = result.McCabe.Edges,
                    Predicates = result.McCabe.Predicates,
                    VG = result.McCabe.VG,
                    MinTestCases = result.McCabe.VG,
                    NistCategory = GetNistCategory(result.McCabe.VG)
                },
                Chepin = new
                {
                    Q = Math.Round(result.Chepin.Q, 2),
                    CountP = result.Chepin.CountP,
                    CountM = result.Chepin.CountM,
                    CountC = result.Chepin.CountC,
                    CountT = result.Chepin.CountT,
                    Variables = result.Chepin.Variables
                }
            };

            string json = JsonConvert.SerializeObject(export, Formatting.Indented);
            File.WriteAllText(filePath, json, Encoding.UTF8);
        }

        public static void ExportPdf(AuditResult result, string filePath)
        {
            // Use PdfSharp to generate a simple PDF report
            try
            {
                using var doc = new PdfSharp.Pdf.PdfDocument();
                doc.Info.Title = "Code Audit Report";
                doc.Info.Author = "ElectroSoftware Audit Tool";

                var page = doc.AddPage();
                var gfx = PdfSharp.Drawing.XGraphics.FromPdfPage(page);

                var titleFont = new PdfSharp.Drawing.XFont("Arial", 18, PdfSharp.Drawing.XFontStyleEx.Bold);
                var headFont = new PdfSharp.Drawing.XFont("Arial", 13, PdfSharp.Drawing.XFontStyleEx.Bold);
                var normalFont = new PdfSharp.Drawing.XFont("Arial", 11, PdfSharp.Drawing.XFontStyleEx.Regular);
                var smallFont = new PdfSharp.Drawing.XFont("Arial", 10, PdfSharp.Drawing.XFontStyleEx.Regular);

                double y = 40;
                double margin = 50;
                double w = page.Width - margin * 2;

                // Title
                gfx.DrawString("Звіт метричного аудиту ПЗ", titleFont, PdfSharp.Drawing.XBrushes.DarkBlue, new PdfSharp.Drawing.XRect(margin, y, w, 30), PdfSharp.Drawing.XStringFormats.TopLeft);
                y += 30;
                gfx.DrawString($"Дата: {DateTime.Now:dd.MM.yyyy HH:mm}   Мова: {result.Language}", normalFont, PdfSharp.Drawing.XBrushes.Gray, new PdfSharp.Drawing.XRect(margin, y, w, 20), PdfSharp.Drawing.XStringFormats.TopLeft);
                y += 30;

                // Verdict banner
                var verdictText = result.Verdict switch
                {
                    "RELEASE_RECOMMENDED" => "✔ RELEASE RECOMMENDED — Код готовий до релізу",
                    "CRITICAL" => "✘ CRITICAL — Обов'язковий рефакторинг",
                    _ => "⚠ REFACTORING REQUIRED — Рекомендується рефакторинг"
                };
                var verdictBrush = result.Verdict switch
                {
                    "RELEASE_RECOMMENDED" => PdfSharp.Drawing.XBrushes.DarkGreen,
                    "CRITICAL" => PdfSharp.Drawing.XBrushes.DarkRed,
                    _ => new PdfSharp.Drawing.XSolidBrush(PdfSharp.Drawing.XColor.FromArgb(180, 120, 0))
                };
                gfx.DrawString(verdictText, headFont, verdictBrush, new PdfSharp.Drawing.XRect(margin, y, w, 24), PdfSharp.Drawing.XStringFormats.TopLeft);
                y += 36;

                // Halstead section
                gfx.DrawString("Метрики Холстеда", headFont, PdfSharp.Drawing.XBrushes.DarkBlue, new PdfSharp.Drawing.XRect(margin, y, w, 20), PdfSharp.Drawing.XStringFormats.TopLeft);
                y += 22;

                var halLines = new[]
                {
                    $"Словник (n): {result.Halstead.n}   Довжина (N): {result.Halstead.N}",
                    $"Об'єм (V): {result.Halstead.V:F2}   Складність (D): {result.Halstead.D:F2}",
                    $"Зусилля (E): {result.Halstead.E:F2}   Час розробки (T): {result.Halstead.T:F1} сек",
                    $"Прогноз помилок (B): {result.Halstead.B:F4}   {'(В нормі — B < 0.5)'}",
                };
                foreach (var l in halLines)
                {
                    gfx.DrawString(l, normalFont, PdfSharp.Drawing.XBrushes.Black, new PdfSharp.Drawing.XRect(margin, y, w, 18), PdfSharp.Drawing.XStringFormats.TopLeft);
                    y += 18;
                }
                y += 10;

                // McCabe section
                gfx.DrawString("Метрика Мак-Кейба (CFG)", headFont, PdfSharp.Drawing.XBrushes.DarkBlue, new PdfSharp.Drawing.XRect(margin, y, w, 20), PdfSharp.Drawing.XStringFormats.TopLeft);
                y += 22;

                var mcLines = new[]
                {
                    $"Кількість вузлів (n): {result.McCabe.Nodes}   Ребер (e): {result.McCabe.Edges}",
                    $"Предикатних вузлів (P): {result.McCabe.Predicates}",
                    $"Цикломатичне число V(G) = P+1 = {result.McCabe.VG}",
                    $"Мінімум тест-кейсів: {result.McCabe.VG}   Категорія NIST: {GetNistCategory(result.McCabe.VG)}",
                };
                foreach (var l in mcLines)
                {
                    gfx.DrawString(l, normalFont, PdfSharp.Drawing.XBrushes.Black, new PdfSharp.Drawing.XRect(margin, y, w, 18), PdfSharp.Drawing.XStringFormats.TopLeft);
                    y += 18;
                }
                y += 10;

                // Chepin section
                gfx.DrawString("Метрика Чепіна", headFont, PdfSharp.Drawing.XBrushes.DarkBlue, new PdfSharp.Drawing.XRect(margin, y, w, 20), PdfSharp.Drawing.XStringFormats.TopLeft);
                y += 22;

                var chLines = new[]
                {
                    $"P (вхідні): {result.Chepin.CountP}   M (модифіковані): {result.Chepin.CountM}",
                    $"C (керуючі): {result.Chepin.CountC}   T (службові): {result.Chepin.CountT}",
                    $"Q = 1×P + 2×M + 3×C + 0.5×T = {result.Chepin.Q:F1}",
                };
                foreach (var l in chLines)
                {
                    gfx.DrawString(l, normalFont, PdfSharp.Drawing.XBrushes.Black, new PdfSharp.Drawing.XRect(margin, y, w, 18), PdfSharp.Drawing.XStringFormats.TopLeft);
                    y += 18;
                }
                y += 16;

                // Managerial conclusion
                gfx.DrawString("Управлінський висновок", headFont, PdfSharp.Drawing.XBrushes.DarkBlue, new PdfSharp.Drawing.XRect(margin, y, w, 20), PdfSharp.Drawing.XStringFormats.TopLeft);
                y += 22;

                string conclusion = BuildConclusion(result);
                // Word wrap simple
                var words = conclusion.Split(' ');
                var line = new StringBuilder();
                foreach (var word in words)
                {
                    if ((line + word).Length > 85)
                    {
                        gfx.DrawString(line.ToString(), smallFont, PdfSharp.Drawing.XBrushes.Black, new PdfSharp.Drawing.XRect(margin, y, w, 16), PdfSharp.Drawing.XStringFormats.TopLeft);
                        y += 16;
                        line.Clear();
                    }
                    line.Append(word + " ");
                }
                if (line.Length > 0)
                    gfx.DrawString(line.ToString(), smallFont, PdfSharp.Drawing.XBrushes.Black, new PdfSharp.Drawing.XRect(margin, y, w, 16), PdfSharp.Drawing.XStringFormats.TopLeft);

                doc.Save(filePath);
            }
            catch (Exception ex)
            {
                throw new Exception($"Помилка генерації PDF: {ex.Message}", ex);
            }
        }

        private static string GetNistCategory(int vg) => vg switch
        {
            <= 10 => "Проста програма (1–10)",
            <= 20 => "Помірна складність (11–20)",
            <= 50 => "Висока складність (21–50)",
            _ => "Не тестується (>50)"
        };

        private static string BuildConclusion(AuditResult r)
        {
            return r.Verdict switch
            {
                "RELEASE_RECOMMENDED" =>
                    $"За результатами комплексного аудиту модуль демонструє низький рівень складності. " +
                    $"Цикломатичне число V(G)={r.McCabe.VG} перебуває в безпечній зоні згідно NIST. " +
                    $"Прогнозована кількість помилок B={r.Halstead.B:F4} значно менша за порогове значення 0.5. " +
                    $"Показник Q={r.Chepin.Q:F1} за Чепіном вказує на помірне інформаційне навантаження. " +
                    $"Рекомендація: модуль ГОТОВИЙ ДО РЕЛІЗУ. Достатньо стандартного покриття Unit-тестами.",
                "CRITICAL" =>
                    $"УВАГА! Модуль демонструє критичний рівень складності. " +
                    $"V(G)={r.McCabe.VG} значно перевищує допустиму норму (>20). " +
                    $"B={r.Halstead.B:F4} вказує на високу ймовірність прихованих дефектів. " +
                    $"Рекомендація: ОБОВ'ЯЗКОВИЙ РЕФАКТОРИНГ перед релізом. Необхідна декомпозиція модуля.",
                _ =>
                    $"Модуль потребує уваги. V(G)={r.McCabe.VG}, B={r.Halstead.B:F4}, Q={r.Chepin.Q:F1}. " +
                    $"Рекомендується провести Code Review та розглянути часткову декомпозицію функцій з " +
                    $"найвищим цикломатичним числом."
            };
        }
    }
}
