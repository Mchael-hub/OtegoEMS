using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace OtegoEMS
{
    /// <summary>Export sa CSV (bubukas sa Excel), Print Preview, at Save as PDF ng kahit anong DataGridView.</summary>
    public static class GridTools
    {
        #region 1. DATA EXTRACTION HELPERS (Pagkuha ng Visible Columns & Cells)

        // Kinukuha lang ang mga columns na naka-Visible = true at naka-ayos base sa pagkakasunod-sunod sa screen
        private static List<DataGridViewColumn> VisibleColumns(DataGridView grid)
        {
            return grid.Columns.Cast<DataGridViewColumn>()
                       .Where(c => c.Visible)
                       .OrderBy(c => c.DisplayIndex)
                       .ToList();
        }

        // Kinukuha ang naka-format na text ng cell (kung ano ang nakikita ng user sa table)
        private static string CellText(DataGridViewRow row, DataGridViewColumn col)
        {
            // DEBUG TIP: FormattedValue ang gamit dito (hindi Value) para kasama ang currency/date formatting
            object v = row.Cells[col.Index].FormattedValue;
            return v == null ? "" : v.ToString();
        }

        #endregion

        #region 2. EXCEL / CSV EXPORT (ExportCsv)

        /// <summary>Nag-e-export ng laman ng DataGridView papuntang .csv file na compatible sa Excel.</summary>
        public static void ExportCsv(DataGridView grid, string defaultName)
        {
            if (grid.Rows.Count == 0)
                throw new InvalidUserInputException("There is no data to export.");

            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Filter = "CSV file (opens in Excel)|*.csv";
                sfd.FileName = defaultName + "_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".csv";
                if (sfd.ShowDialog() != DialogResult.OK) return;

                List<DataGridViewColumn> cols = VisibleColumns(grid);
                StringBuilder sb = new StringBuilder();

                // 1. Isulat muna ang column headers sa unang linya
                sb.AppendLine(string.Join(",", cols.Select(c => Csv(c.HeaderText))));

                // 2. Isulat ang bawat row ng table
                foreach (DataGridViewRow row in grid.Rows)
                {
                    sb.AppendLine(string.Join(",", cols.Select(c => Csv(CellText(row, c)))));
                }

                // DEBUG TIP: Naka-UTF8 with BOM (true) ito para hindi masira ang 'Ñ' at '₱' signs pag binuksan sa Excel
                File.WriteAllText(sfd.FileName, sb.ToString(), new UTF8Encoding(true));
                UiMessage.Info("File exported:" + Environment.NewLine + sfd.FileName);
            }
        }

        // Nililinis ang cell text para hindi masira ang columns ng CSV kapag may comma o quotes
        private static string Csv(string value)
        {
            if (value == null) value = "";

            // Security: Iwas "CSV injection" (Excel formula execution) kapag nagsimula sa = + - @
            if (value.Length > 0 && "=+-@".IndexOf(value[0]) >= 0)
                value = "'" + value;

            // Kapag may comma, double-quote, o new line, ibalot sa double quotes ("...")
            if (value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0)
                value = "\"" + value.Replace("\"", "\"\"") + "\"";

            return value;
        }

        #endregion

        #region 3. REPORT DOCUMENT RENDERER (BuildDocument)

        /// <summary>
        /// Nagbu-build ng printable report document mula sa DataGridView
        /// (ginagamit pareho ng PrintPreview at SavePdf).
        /// </summary>
        private static PrintDocument BuildDocument(DataGridView grid, string title)
        {
            if (grid.Rows.Count == 0)
                throw new InvalidUserInputException("There is no data to print.");

            List<DataGridViewColumn> cols = VisibleColumns(grid);
            int rowIndex = 0; // Tracker kung pang-ilang row na ang nado-drawing
            int pageNo = 0;   // Tracker ng page number sa baba

            PrintDocument doc = new PrintDocument();
            doc.DocumentName = title;
            doc.DefaultPageSettings.Landscape = true; // Naka-Landscape para kasya ang maraming columns

            // Reset counters tuwing magsisimula ang bagong print job
            doc.BeginPrint += (s, e) => { rowIndex = 0; pageNo = 0; };

            doc.PrintPage += (s, e) =>
            {
                pageNo++;
                Graphics g = e.Graphics;
                Rectangle m = e.MarginBounds;
                int y = m.Top;

                using (Font fBrand = new Font("Segoe UI", 16f, FontStyle.Bold))
                using (Font fTitle = new Font("Segoe UI", 12f, FontStyle.Bold))
                using (Font fSmall = new Font("Segoe UI", 8.5f))
                using (Font fHead = new Font("Segoe UI", 9f, FontStyle.Bold))
                using (Font fBody = new Font("Segoe UI", 9f))
                using (Brush bNavy = new SolidBrush(Theme.Navy))
                using (Brush bTeal = new SolidBrush(Theme.Primary))
                using (Brush bMuted = new SolidBrush(Theme.Muted))
                using (Brush bText = new SolidBrush(Theme.TextDark))
                using (Brush bWhite = new SolidBrush(Color.White))
                using (Brush bAlt = new SolidBrush(Theme.RowAlt))
                using (Pen pLine = new Pen(Theme.Border))
                using (StringFormat sf = new StringFormat())
                {
                    sf.Trimming = StringTrimming.EllipsisCharacter; // Lalagyan ng "..." pag lumampas sa cell width
                    sf.FormatFlags = StringFormatFlags.NoWrap;
                    sf.LineAlignment = StringAlignment.Center;

                    // --- STEP 1: Report Title & Metadata Header ---
                    g.DrawString("OTEGO COMPANY", fBrand, bNavy, m.Left, y);
                    y += 30;
                    g.DrawString(title, fTitle, bTeal, m.Left, y);
                    y += 24;

                    string who = Session.IsLoggedIn ? Session.FullName : "-";
                    g.DrawString("Printed: " + DateTime.Now.ToString("MMM dd, yyyy hh:mm tt") + "   |   By: " + who,
                                 fSmall, bMuted, m.Left, y);
                    y += 28;

                    // Pantay-pantay na hati ng lapad (colW) para sa lahat ng visible columns
                    float colW = (float)m.Width / cols.Count;
                    const int rowH = 26;

                    // --- STEP 2: Table Header Bar (Uulitin sa bawat bagong page) ---
                    g.FillRectangle(bNavy, m.Left, y, m.Width, rowH);
                    for (int c = 0; c < cols.Count; c++)
                    {
                        RectangleF cell = new RectangleF(m.Left + c * colW + 4, y, colW - 8, rowH);
                        g.DrawString(cols[c].HeaderText, fHead, bWhite, cell, sf);
                    }
                    y += rowH;

                    // --- STEP 3: Data Rows Loop (Hanggang mapuno ang page) ---
                    int shown = 0;
                    while (rowIndex < grid.Rows.Count)
                    {
                        // DEBUG TIP: Kapag umabot na sa bottom margin, ititigil muna ang loop at magbubukas ng next page
                        if (y + rowH > m.Bottom - 24)
                        {
                            e.HasMorePages = true;
                            break;
                        }

                        DataGridViewRow row = grid.Rows[rowIndex];
                        if (shown % 2 == 1) g.FillRectangle(bAlt, m.Left, y, m.Width, rowH); // Alternating row color

                        for (int c = 0; c < cols.Count; c++)
                        {
                            RectangleF cell = new RectangleF(m.Left + c * colW + 4, y, colW - 8, rowH);
                            g.DrawString(CellText(row, cols[c]), fBody, bText, cell, sf);
                        }
                        g.DrawLine(pLine, m.Left, y + rowH, m.Right, y + rowH);

                        y += rowH;
                        rowIndex++;
                        shown++;
                    }

                    // --- STEP 4: Page Number Footer ---
                    g.DrawString("Page " + pageNo, fSmall, bMuted, m.Right - 50, m.Bottom - 14);
                }
            };

            return doc;
        }

        #endregion

        #region 4. PRINT PREVIEW, PDF EXPORT & DROPDOWN MENU

        /// <summary>Nagbubukas ng Print Preview window para sa DataGridView.</summary>
        public static void PrintPreview(DataGridView grid, string title)
        {
            ShowPreview(BuildDocument(grid, title));
        }

        /// <summary>Sine-save ang DataGridView report bilang PDF gamit ang built-in "Microsoft Print to PDF".</summary>
        public static void SavePdf(DataGridView grid, string title)
        {
            SaveDocumentAsPdf(BuildDocument(grid, title), title);
        }

        /// <summary>Generic Print Preview dialog para sa kahit anong PrintDocument (reports, payslips, etc.).</summary>
        public static void ShowPreview(PrintDocument doc)
        {
            using (PrintPreviewDialog dlg = new PrintPreviewDialog())
            {
                dlg.Document = doc;
                dlg.Width = 1050;
                dlg.Height = 720;
                dlg.StartPosition = FormStartPosition.CenterScreen;
                dlg.ShowDialog();
            }
        }

        /// <summary>Generic PDF exporter para sa kahit anong PrintDocument (reports o PayslipPrinter).</summary>
        public static void SaveDocumentAsPdf(PrintDocument doc, string title)
        {
            // DEBUG TIP: Sine-check kung naka-install/enabled sa Windows ang "Microsoft Print to PDF" virtual printer
            const string pdfPrinter = "Microsoft Print to PDF";
            bool found = false;
            foreach (string p in PrinterSettings.InstalledPrinters)
            {
                if (string.Equals(p, pdfPrinter, StringComparison.OrdinalIgnoreCase))
                {
                    found = true;
                    break;
                }
            }

            if (!found)
                throw new InvalidUserInputException(
                    "PDF export needs the \"Microsoft Print to PDF\" printer, which comes with Windows 10 and 11." +
                    Environment.NewLine + "Turn it on in Windows Features, or use Print Preview instead.");

            // Tinatanggal ang illegal filename characters sa title (hal. / \ : * ? " < > |)
            string safeName = title;
            foreach (char bad in Path.GetInvalidFileNameChars())
                safeName = safeName.Replace(bad.ToString(), "");
            safeName = safeName.Replace(' ', '_');

            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Title = "Save as PDF";
                dlg.Filter = "PDF file (*.pdf)|*.pdf";
                dlg.FileName = safeName + "_" + DateTime.Now.ToString("yyyyMMdd") + ".pdf";
                if (dlg.ShowDialog() != DialogResult.OK) return;

                // Silent print papunta sa PDF file (walang "Printing page 1..." popup)
                doc.PrinterSettings.PrinterName = pdfPrinter;
                doc.PrinterSettings.PrintToFile = true;
                doc.PrinterSettings.PrintFileName = dlg.FileName;
                doc.PrintController = new StandardPrintController();
                doc.Print();

                if (UiMessage.Confirm("PDF saved:" + Environment.NewLine + dlg.FileName +
                                      Environment.NewLine + Environment.NewLine + "Open it now?"))
                {
                    System.Diagnostics.Process.Start(dlg.FileName);
                }
            }
        }

        /// <summary>Nagpapakita ng maliit na dropdown menu sa ilalim ng Print/Export button.</summary>
        public static void ShowPrintChoice(Control anchor, Action preview, Action savePdf)
        {
            ContextMenuStrip menu = new ContextMenuStrip { Font = Theme.Body(10f), ShowImageMargin = false };
            menu.Items.Add("Print or preview...", null, (s, e) => RunSafe(preview));
            menu.Items.Add("Save as PDF...", null, (s, e) => RunSafe(savePdf));
            menu.Show(anchor, new Point(0, anchor.Height + 2));
        }

        // Wrapper para siguradong sasaluhin ng UiMessage.ShowError ang anumang error sa menu click
        private static void RunSafe(Action a)
        {
            try { a(); }
            catch (Exception ex) { UiMessage.ShowError(ex); }
        }

        #endregion
    }
}