using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;
using CodeAudit.Models;
using CodeAudit.Services;

namespace CodeAudit
{
    public partial class MainWindow : Window
    {
        private AuditResult? _lastResult;
        private ObservableCollection<ChepinVariable>? _chepinVars;
        private List<HalsteadToken> _allOperators = new();
        private List<HalsteadToken> _allOperands = new();

        public MainWindow()
        {
            InitializeComponent();
        }

        // ─────────────────── Event Handlers ───────────────────

        private void RunAudit_Click(object sender, RoutedEventArgs e)
        {
            var code = TxtCode.Text.Trim();
            if (string.IsNullOrEmpty(code))
            {
                TxtStatus.Text = "⚠ Введіть або завантажте код для аналізу.";
                return;
            }

            try
            {
                BtnRun.IsEnabled = false;
                TxtStatus.Text = "⏳ Виконується аудит...";

                var language = (CbLanguage.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Python";
                _lastResult = AuditService.Analyze(code, language);

                UpdateHalsteadTab(_lastResult.Halstead);
                UpdateMcCabeTab(_lastResult.McCabe);
                UpdateChepinTab(_lastResult.Chepin);
                UpdateReportTab(_lastResult);

                BtnExportJson.IsEnabled = true;
                BtnExportPdf.IsEnabled = true;
                TxtStatus.Text = $"✅ Аудит завершено. Мова: {language}. V(G)={_lastResult.McCabe.VG}, B={_lastResult.Halstead.B:F4}, Q={_lastResult.Chepin.Q:F1}";
            }
            catch (Exception ex)
            {
                TxtStatus.Text = $"❌ Помилка: {ex.Message}";
                MessageBox.Show($"Помилка під час аудиту:\n{ex.Message}", "Помилка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnRun.IsEnabled = true;
            }
        }

        private void LoadFile_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Filter = "Code files|*.py;*.cs;*.js;*.ts;*.cpp;*.c;*.java;*.txt|All files|*.*",
                Title = "Завантажити файл коду"
            };
            if (dlg.ShowDialog() == true)
            {
                TxtCode.Text = File.ReadAllText(dlg.FileName);
                TxtStatus.Text = $"📂 Завантажено: {System.IO.Path.GetFileName(dlg.FileName)}";

                // Auto-select language
                var ext = System.IO.Path.GetExtension(dlg.FileName).ToLower();
                if (ext == ".py") CbLanguage.SelectedIndex = 0;
                else if (ext is ".cs") CbLanguage.SelectedIndex = 1;
                else if (ext is ".js" or ".ts") CbLanguage.SelectedIndex = 2;
            }
        }

        private void ExportJson_Click(object sender, RoutedEventArgs e)
        {
            if (_lastResult == null) return;
            var dlg = new SaveFileDialog { Filter = "JSON files|*.json", FileName = "audit_report.json" };
            if (dlg.ShowDialog() == true)
            {
                try
                {
                    ExportService.ExportJson(_lastResult, dlg.FileName);
                    MessageBox.Show("✅ JSON успішно збережено!", "Експорт", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Помилка: {ex.Message}", "Помилка", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void ExportPdf_Click(object sender, RoutedEventArgs e)
        {
            if (_lastResult == null) return;
            var dlg = new SaveFileDialog { Filter = "PDF files|*.pdf", FileName = "audit_report.pdf" };
            if (dlg.ShowDialog() == true)
            {
                try
                {
                    ExportService.ExportPdf(_lastResult, dlg.FileName);
                    MessageBox.Show("✅ PDF успішно збережено!", "Експорт", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Помилка: {ex.Message}", "Помилка", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void SearchBox_GotFocus(object sender, RoutedEventArgs e)
        {
            if (sender is TextBox tb && (tb.Text.StartsWith("🔍")))
                tb.Text = "";
        }

        private void SearchBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (sender is TextBox tb && string.IsNullOrEmpty(tb.Text))
                tb.Text = tb.Name == "TxtOpSearch" ? "🔍 Пошук оператора..." : "🔍 Пошук операнда...";
        }

        private void OpSearch_Changed(object sender, TextChangedEventArgs e)
        {
            if (_allOperators.Count == 0) return;
            var q = TxtOpSearch.Text.TrimStart('🔍', ' ').ToLower();
            DgOperators.ItemsSource = string.IsNullOrEmpty(q) || q == "ошук оператора..."
                ? _allOperators
                : _allOperators.Where(t => t.Token.ToLower().Contains(q)).ToList();
        }

        private void OpndSearch_Changed(object sender, TextChangedEventArgs e)
        {
            if (_allOperands.Count == 0) return;
            var q = TxtOpndSearch.Text.TrimStart('🔍', ' ').ToLower();
            DgOperands.ItemsSource = string.IsNullOrEmpty(q) || q == "ошук операнда..."
                ? _allOperands
                : _allOperands.Where(t => t.Token.ToLower().Contains(q)).ToList();
        }

        private void ChepinType_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (_lastResult == null || _chepinVars == null) return;
            // Recalculate Q
            double q = _chepinVars.Sum(v => v.Weight);
            LblQ.Text = q.ToString("F1");
            _lastResult.Chepin.Variables = _chepinVars.ToList();
            UpdateChepinCards(_lastResult.Chepin);
        }

        // ─────────────────── UI Update Methods ───────────────────

        private void UpdateHalsteadTab(HalsteadResult h)
        {
            LblV.Text = h.V.ToString("F2");
            LblD.Text = h.D.ToString("F2");
            LblE.Text = h.E.ToString("F0");
            LblB.Text = h.B.ToString("F4");
            LblN1Info.Text = $"  n1={h.n1}  N1={h.N1}";
            LblN2Info.Text = $"  n2={h.n2}  N2={h.N2}";

            // Color B based on threshold
            LblB.Foreground = h.B < 0.5
                ? new SolidColorBrush(Color.FromRgb(76, 175, 80))
                : h.B < 2.0
                    ? new SolidColorBrush(Color.FromRgb(255, 193, 7))
                    : new SolidColorBrush(Color.FromRgb(244, 67, 54));

            _allOperators = h.Operators;
            _allOperands = h.Operands;
            DgOperators.ItemsSource = _allOperators;
            DgOperands.ItemsSource = _allOperands;
        }

        private void UpdateMcCabeTab(McCabeResult mc)
        {
            LblNodes.Text = mc.Nodes.ToString();
            LblEdges.Text = mc.Edges.ToString();
            LblPredicates.Text = mc.Predicates.ToString();
            LblVG.Text = mc.VG.ToString();

            string nist = mc.VG switch
            {
                <= 10 => "Проста (1–10)",
                <= 20 => "Помірна (11–20)",
                <= 50 => "Висока (21–50)",
                _ => "Критична (>50)"
            };
            LblNist.Text = nist;
            LblVG.Foreground = mc.VG <= 10
                ? new SolidColorBrush(Color.FromRgb(76, 175, 80))
                : mc.VG <= 20
                    ? new SolidColorBrush(Color.FromRgb(255, 193, 7))
                    : new SolidColorBrush(Color.FromRgb(244, 67, 54));

            DrawCfg(mc.Graph);
        }

        private void UpdateChepinTab(ChepinResult ch)
        {
            _chepinVars = new ObservableCollection<ChepinVariable>(ch.Variables);
            DgChepin.ItemsSource = _chepinVars;
            UpdateChepinCards(ch);
        }

        private void UpdateChepinCards(ChepinResult ch)
        {
            LblP.Text = ch.CountP.ToString();
            LblM.Text = ch.CountM.ToString();
            LblC.Text = ch.CountC.ToString();
            LblT.Text = ch.CountT.ToString();
            LblQ.Text = ch.Q.ToString("F1");
        }

        private void UpdateReportTab(AuditResult r)
        {
            // Verdict Banner
            switch (r.Verdict)
            {
                case "RELEASE_RECOMMENDED":
                    VerdictBanner.Background = new SolidColorBrush(Color.FromRgb(27, 64, 39));
                    VerdictIcon.Text = "✅";
                    VerdictTitle.Text = "Release Recommended";
                    VerdictSubtitle.Text = $"V(G)={r.McCabe.VG} ≤ 10  •  B={r.Halstead.B:F4} < 0.5  •  Модуль готовий до релізу";
                    VerdictCode.Text = "SAFE";
                    VerdictBadge.Background = new SolidColorBrush(Color.FromRgb(76, 175, 80));
                    break;
                case "CRITICAL":
                    VerdictBanner.Background = new SolidColorBrush(Color.FromRgb(74, 20, 20));
                    VerdictIcon.Text = "🚨";
                    VerdictTitle.Text = "Critical: Refactoring Required";
                    VerdictSubtitle.Text = $"V(G)={r.McCabe.VG} > 20  або  B={r.Halstead.B:F4} > 2.0  •  Обов'язковий рефакторинг";
                    VerdictCode.Text = "CRITICAL";
                    VerdictBadge.Background = new SolidColorBrush(Color.FromRgb(244, 67, 54));
                    break;
                default:
                    VerdictBanner.Background = new SolidColorBrush(Color.FromRgb(64, 50, 10));
                    VerdictIcon.Text = "⚠️";
                    VerdictTitle.Text = "Refactoring Required";
                    VerdictSubtitle.Text = $"V(G)={r.McCabe.VG}  •  B={r.Halstead.B:F4}  •  Рекомендується перегляд коду";
                    VerdictCode.Text = "WARNING";
                    VerdictBadge.Background = new SolidColorBrush(Color.FromRgb(255, 193, 7));
                    break;
            }

            // Report text
            TxtReport.Text = BuildManagerialReport(r);

            // Charts
            DrawCharts(r);
        }

        private string BuildManagerialReport(AuditResult r)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("═══════════════════════════════════════════════");
            sb.AppendLine("  ТЕХНІЧНИЙ АУДИТ — MANAGERIAL REPORT");
            sb.AppendLine($"  Дата: {DateTime.Now:dd.MM.yyyy HH:mm}   Мова: {r.Language}");
            sb.AppendLine("═══════════════════════════════════════════════");
            sb.AppendLine();
            sb.AppendLine("📊 МЕТРИКА ХОЛСТЕДА");
            sb.AppendLine($"  Словник (n) = {r.Halstead.n}  |  Довжина (N) = {r.Halstead.N}");
            sb.AppendLine($"  Об'єм (V) = {r.Halstead.V:F2} біт");
            sb.AppendLine($"  Складність (D) = {r.Halstead.D:F2}");
            sb.AppendLine($"  Зусилля (E) = {r.Halstead.E:F1} елем. операцій");
            sb.AppendLine($"  Час розробки (T) = {r.Halstead.T:F1} сек ≈ {r.Halstead.T / 60:F1} хв");
            sb.AppendLine($"  Прогноз помилок (B) = {r.Halstead.B:F4}");
            sb.AppendLine();
            sb.AppendLine("🔀 МЕТРИКА МАК-КЕЙБА");
            sb.AppendLine($"  Вузлів (n) = {r.McCabe.Nodes}  |  Ребер (e) = {r.McCabe.Edges}");
            sb.AppendLine($"  Предикатних вузлів P = {r.McCabe.Predicates}");
            sb.AppendLine($"  Цикломатичне число V(G) = P+1 = {r.McCabe.VG}");
            sb.AppendLine($"  Мін. тест-кейсів: {r.McCabe.VG}  |  Час QA: {r.McCabe.VG * 0.5:F1} люд-год");
            string nistCat = r.McCabe.VG switch { <= 10 => "Проста (1–10)", <= 20 => "Помірна (11–20)", <= 50 => "Висока (21–50)", _ => "Критична (>50)" };
            sb.AppendLine($"  Категорія NIST: {nistCat}");
            sb.AppendLine();
            sb.AppendLine("📋 МЕТРИКА ЧЕПІНА");
            sb.AppendLine($"  P={r.Chepin.CountP}×1 + M={r.Chepin.CountM}×2 + C={r.Chepin.CountC}×3 + T={r.Chepin.CountT}×0.5");
            sb.AppendLine($"  Q = {r.Chepin.Q:F1}");
            sb.AppendLine();
            sb.AppendLine("─────────────────────────────────────────────");
            sb.AppendLine("💼 УПРАВЛІНСЬКИЙ ВИСНОВОК");
            sb.AppendLine("─────────────────────────────────────────────");
            sb.AppendLine();

            switch (r.Verdict)
            {
                case "RELEASE_RECOMMENDED":
                    sb.AppendLine("✅ РЕКОМЕНДАЦІЯ: RELEASE RECOMMENDED");
                    sb.AppendLine();
                    sb.AppendLine("За результатами комплексного аудиту модуль");
                    sb.AppendLine("демонструє низький рівень складності.");
                    sb.AppendLine();
                    sb.AppendLine($"V(G)={r.McCabe.VG} ≤ 10 — код знаходиться в");
                    sb.AppendLine("безпечній зоні згідно зі стандартами NIST.");
                    sb.AppendLine($"B={r.Halstead.B:F4} < 0.5 — ймовірність прихованих");
                    sb.AppendLine("дефектів мінімальна.");
                    sb.AppendLine();
                    sb.AppendLine("Дії PM:");
                    sb.AppendLine($"• Заплануйте {r.McCabe.VG} тест-кейсів для QA");
                    sb.AppendLine($"• Час QA: ~{r.McCabe.VG * 0.5:F1} людино-годин");
                    sb.AppendLine("• Стандартне покриття Unit-тестами достатнє");
                    sb.AppendLine("• Бюджет на підтримку — мінімальний");
                    break;

                case "CRITICAL":
                    sb.AppendLine("🚨 РЕКОМЕНДАЦІЯ: CRITICAL — ЗУПИНИТИ РЕЛІЗ");
                    sb.AppendLine();
                    sb.AppendLine("Модуль має КРИТИЧНИЙ рівень складності.");
                    sb.AppendLine("Реліз без рефакторингу несе значні ризики.");
                    sb.AppendLine();
                    sb.AppendLine("Дії PM:");
                    sb.AppendLine("• ЗАБЛОКУВАТИ реліз до проведення рефакторингу");
                    sb.AppendLine("• Провести обов'язковий Code Review");
                    sb.AppendLine("• Декомпозиція: розбити на підмодулі V(G) ≤ 10");
                    sb.AppendLine("• Збільшити бюджет на тестування мінімум ×3");
                    break;

                default:
                    sb.AppendLine("⚠️ РЕКОМЕНДАЦІЯ: REFACTORING REQUIRED");
                    sb.AppendLine();
                    sb.AppendLine("Модуль перевищує рекомендовані норми.");
                    sb.AppendLine();
                    sb.AppendLine("Дії PM:");
                    sb.AppendLine("• Провести Code Review перед релізом");
                    sb.AppendLine($"• Заплануйте {r.McCabe.VG} тест-кейсів для QA");
                    sb.AppendLine("• Розглянути декомпозицію складних функцій");
                    sb.AppendLine("• Застосувати принцип SRP для зниження Q");
                    break;
            }

            sb.AppendLine();
            sb.AppendLine("═══════════════════════════════════════════════");

            return sb.ToString();
        }

        // ─────────────────── CFG Drawing ───────────────────

        private void DrawCfg(List<CfgNode> nodes)
        {
            CfgCanvas.Children.Clear();
            if (nodes.Count == 0) return;

            double nodeW = 200, nodeH = 38, hPad = 60, vPad = 70;
            double canvasH = nodes.Count * vPad + 60;
            CfgCanvas.Height = Math.Max(canvasH, 400);
            CfgCanvas.Width = 680;

            // Layout: two-column layout for alternating nodes to show branching visually
            for (int i = 0; i < nodes.Count; i++)
            {
                var node = nodes[i];
                node.X = (CfgCanvas.Width - nodeW) / 2;
                node.Y = 30 + i * vPad;
            }

            // Draw edges first (behind nodes)
            foreach (var node in nodes)
            {
                foreach (var succId in node.Successors)
                {
                    var succ = nodes.FirstOrDefault(n => n.Id == succId);
                    if (succ == null) continue;

                    double x1 = node.X + nodeW / 2;
                    double y1 = node.Y + nodeH;
                    double x2 = succ.X + nodeW / 2;
                    double y2 = succ.Y;

                    // Draw arrow line
                    var line = new Line
                    {
                        X1 = x1, Y1 = y1, X2 = x2, Y2 = y2,
                        Stroke = new SolidColorBrush(Color.FromRgb(100, 100, 160)),
                        StrokeThickness = 1.5,
                        StrokeDashArray = Math.Abs(succ.Y - node.Y) > vPad * 1.5
                            ? new DoubleCollection { 4, 3 } : null
                    };
                    CfgCanvas.Children.Add(line);

                    // Arrowhead
                    double angle = Math.Atan2(y2 - y1, x2 - x1);
                    DrawArrowhead(x2, y2, angle);
                }
            }

            // Draw nodes
            foreach (var node in nodes)
            {
                bool isStartEnd = node.Label is "START" or "END";
                bool isPred = node.IsPredicate;

                var rect = new Border
                {
                    Width = nodeW,
                    Height = nodeH,
                    CornerRadius = isStartEnd ? new CornerRadius(nodeH / 2) : (isPred ? new CornerRadius(8) : new CornerRadius(6)),
                    Background = isStartEnd
                        ? new SolidColorBrush(Color.FromRgb(180, 100, 30))
                        : isPred
                            ? new SolidColorBrush(Color.FromRgb(80, 60, 180))
                            : new SolidColorBrush(Color.FromRgb(40, 120, 80)),
                    BorderThickness = new Thickness(1.5),
                    BorderBrush = isStartEnd
                        ? new SolidColorBrush(Color.FromRgb(220, 140, 60))
                        : isPred
                            ? new SolidColorBrush(Color.FromRgb(140, 120, 255))
                            : new SolidColorBrush(Color.FromRgb(80, 180, 120)),
                    Child = new TextBlock
                    {
                        Text = $"N{node.Id}: {node.Label}",
                        Foreground = Brushes.White,
                        FontSize = 11,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        Margin = new Thickness(8, 0, 8, 0),
                        ToolTip = node.Label
                    }
                };

                Canvas.SetLeft(rect, node.X);
                Canvas.SetTop(rect, node.Y);
                CfgCanvas.Children.Add(rect);
            }
        }

        private void DrawArrowhead(double tipX, double tipY, double angle)
        {
            double size = 8;
            double a1 = angle + Math.PI * 0.85;
            double a2 = angle - Math.PI * 0.85;
            var poly = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(tipX, tipY),
                    new Point(tipX + size * Math.Cos(a1), tipY + size * Math.Sin(a1)),
                    new Point(tipX + size * Math.Cos(a2), tipY + size * Math.Sin(a2)),
                },
                Fill = new SolidColorBrush(Color.FromRgb(100, 100, 160))
            };
            CfgCanvas.Children.Add(poly);
        }

        // ─────────────────── Chart Drawing ───────────────────

        private void DrawCharts(AuditResult r)
        {
            ChartCanvas.Children.Clear();
            double cw = 288;
            double y = 0;

            // Bar chart: V(G) vs NIST threshold
            DrawBarChart(y, cw, "V(G) — Цикломатична складність",
                new[] { ("V(G)", (double)r.McCabe.VG, Color.FromRgb(108, 99, 255)), ("NIST Max", 10.0, Color.FromRgb(244, 67, 54)) },
                30);
            y += 180;

            // Bar chart: Halstead metrics
            DrawBarChart(y, cw, "Метрики Холстеда (нормалізовано)",
                new[]
                {
                    ("n1", (double)r.Halstead.n1, Color.FromRgb(79, 195, 247)),
                    ("n2", (double)r.Halstead.n2, Color.FromRgb(129, 199, 132)),
                    ("N/10", r.Halstead.N / 10.0, Color.FromRgb(255, 183, 77)),
                    ("D", r.Halstead.D, Color.FromRgb(239, 108, 99)),
                },
                50);
            y += 180;

            // Pie chart: Chepin distribution
            DrawPieChart(y, cw, "Розподіл змінних (Чепін)",
                new[]
                {
                    ($"P={r.Chepin.CountP}", r.Chepin.CountP, Color.FromRgb(76, 175, 80)),
                    ($"M={r.Chepin.CountM}", r.Chepin.CountM, Color.FromRgb(41, 182, 246)),
                    ($"C={r.Chepin.CountC}", r.Chepin.CountC, Color.FromRgb(255, 140, 0)),
                    ($"T={r.Chepin.CountT}", r.Chepin.CountT, Color.FromRgb(158, 158, 158)),
                });
        }

        private void DrawBarChart(double startY, double width, string title,
            (string label, double value, Color color)[] bars, double maxVal)
        {
            double margin = 10, barH = 24, spacing = 12;
            double chartLeft = margin + 50, chartRight = width - margin;
            double chartWidth = chartRight - chartLeft;

            // Title
            var titleTb = new TextBlock
            {
                Text = title,
                Foreground = Brushes.White,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold
            };
            Canvas.SetLeft(titleTb, margin);
            Canvas.SetTop(titleTb, startY);
            ChartCanvas.Children.Add(titleTb);

            double maxValue = Math.Max(bars.Max(b => b.value), maxVal);
            if (maxValue == 0) maxValue = 1;

            for (int i = 0; i < bars.Length; i++)
            {
                var (label, value, color) = bars[i];
                double y = startY + 22 + i * (barH + spacing);

                // Label
                var labelTb = new TextBlock
                {
                    Text = label,
                    Foreground = new SolidColorBrush(Color.FromRgb(176, 179, 198)),
                    FontSize = 10,
                    Width = 44,
                    TextAlignment = TextAlignment.Right
                };
                Canvas.SetLeft(labelTb, margin);
                Canvas.SetTop(labelTb, y + (barH - 14) / 2);
                ChartCanvas.Children.Add(labelTb);

                // Background bar
                var bgRect = new Rectangle
                {
                    Width = chartWidth,
                    Height = barH,
                    Fill = new SolidColorBrush(Color.FromRgb(40, 43, 64)),
                    RadiusX = 4, RadiusY = 4
                };
                Canvas.SetLeft(bgRect, chartLeft);
                Canvas.SetTop(bgRect, y);
                ChartCanvas.Children.Add(bgRect);

                // Value bar
                double barWidth = chartWidth * (value / maxValue);
                if (barWidth > 0)
                {
                    var bar = new Rectangle
                    {
                        Width = Math.Max(barWidth, 4),
                        Height = barH,
                        Fill = new SolidColorBrush(color),
                        RadiusX = 4, RadiusY = 4
                    };
                    Canvas.SetLeft(bar, chartLeft);
                    Canvas.SetTop(bar, y);
                    ChartCanvas.Children.Add(bar);
                }

                // Value text
                var valTb = new TextBlock
                {
                    Text = value.ToString("F1"),
                    Foreground = Brushes.White,
                    FontSize = 10,
                    FontWeight = FontWeights.Bold
                };
                Canvas.SetLeft(valTb, chartLeft + Math.Max(barWidth + 4, 8));
                Canvas.SetTop(valTb, y + (barH - 14) / 2);
                ChartCanvas.Children.Add(valTb);
            }
        }

        private void DrawPieChart(double startY, double width, string title,
            (string label, int value, Color color)[] slices)
        {
            double cx = width / 2, cy = startY + 110;
            double r = 60;
            int total = slices.Sum(s => s.value);
            if (total == 0) total = 1;

            var titleTb = new TextBlock
            {
                Text = title,
                Foreground = Brushes.White,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold
            };
            Canvas.SetLeft(titleTb, 10);
            Canvas.SetTop(titleTb, startY);
            ChartCanvas.Children.Add(titleTb);

            double startAngle = -Math.PI / 2;
            int legendY = 0;
            foreach (var (label, value, color) in slices)
            {
                if (value == 0) continue;
                double sweep = 2 * Math.PI * value / total;

                // Draw pie slice
                var geo = new PathGeometry();
                var fig = new PathFigure { StartPoint = new Point(cx, cy), IsClosed = true };
                fig.Segments.Add(new LineSegment(
                    new Point(cx + r * Math.Cos(startAngle), cy + r * Math.Sin(startAngle)), true));
                // Arc approximation
                int steps = Math.Max(2, (int)(sweep * 20));
                for (int s = 1; s <= steps; s++)
                {
                    double a = startAngle + sweep * s / steps;
                    fig.Segments.Add(new LineSegment(new Point(cx + r * Math.Cos(a), cy + r * Math.Sin(a)), true));
                }
                geo.Figures.Add(fig);

                var path = new Path
                {
                    Data = geo,
                    Fill = new SolidColorBrush(color),
                    Stroke = new SolidColorBrush(Color.FromRgb(26, 29, 46)),
                    StrokeThickness = 2
                };
                ChartCanvas.Children.Add(path);

                // Legend
                var legendBox = new Rectangle { Width = 10, Height = 10, Fill = new SolidColorBrush(color), RadiusX = 2, RadiusY = 2 };
                Canvas.SetLeft(legendBox, cx + r + 16);
                Canvas.SetTop(legendBox, startY + 25 + legendY);
                ChartCanvas.Children.Add(legendBox);

                double pct = total > 0 ? (double)value / total * 100 : 0;
                var legendTb = new TextBlock
                {
                    Text = $"{label} ({pct:F0}%)",
                    Foreground = new SolidColorBrush(Color.FromRgb(176, 179, 198)),
                    FontSize = 10
                };
                Canvas.SetLeft(legendTb, cx + r + 30);
                Canvas.SetTop(legendTb, startY + 23 + legendY);
                ChartCanvas.Children.Add(legendTb);
                legendY += 18;

                startAngle += sweep;
            }
        }
    }
}
