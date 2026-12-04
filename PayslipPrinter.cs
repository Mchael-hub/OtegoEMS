using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;

namespace OtegoEMS
{
    
    public static class PayslipPrinter
    {
        #region 1. PAGE LAYOUT CONSTANTS (Sukat at Pagitan ng Payslips)

        // Sukat sa 1/100 inch (standard unit ng System.Drawing.Printing)
        private const int SlipHeight = 266; // Taas ng isang payslip strip
        private const int SlipGap = 24;     // Pagitan ng dalawang payslip (dito ilalagay ang cut line)

        #endregion

        #region 2. PRINT DOCUMENT BUILDER (Pagination & Cut Lines)

        /// <summary>
        /// Gumagawa ng PrintDocument mula sa listahan ng DataRow (galing sa vw_PayrollItems).
        /// Isang DataRow = isang payslip strip.
        /// </summary>
        public static PrintDocument Build(IList<DataRow> rows)
        {
            if (rows == null || rows.Count == 0)
                throw new InvalidUserInputException("There is no payslip to print.");

            int idx = 0; // Tracker kung pang-ilang payslip na ang nado-drawing
            PrintDocument doc = new PrintDocument();
            doc.DocumentName = "Payslip";
            doc.DefaultPageSettings.Landscape = false;

            // I-reset ang index tuwing magsisimula ang bagong print job (e.g., Print Preview -> Actual Print)
            doc.BeginPrint += (s, e) => { idx = 0; };

            doc.PrintPage += (s, e) =>
            {
                Rectangle m = e.MarginBounds;

                // Kinukwenta kung ilang payslip ang kasya sa isang page base sa taas ng margin
                int perPage = Math.Max(1, (m.Height + SlipGap) / (SlipHeight + SlipGap));

                int y = m.Top;
                for (int n = 0; n < perPage && idx < rows.Count; n++)
                {
                    // I-drawing ang kasalukuyang payslip sa Y coordinate na ito
                    DrawPayslip(e.Graphics, new Rectangle(m.Left, y, m.Width, SlipHeight), rows[idx]);
                    idx++;
                    y += SlipHeight + SlipGap;

                    // Mag-drawing ng dashed cut line sa pagitan ng dalawang payslip (hindi lalagyan sa pinakababa)
                    if (n < perPage - 1 && idx < rows.Count)
                    {
                        using (Pen cut = new Pen(Color.FromArgb(170, 170, 170)) { DashStyle = DashStyle.Dash })
                        {
                            int cy = y - SlipGap / 2;
                            e.Graphics.DrawLine(cut, m.Left, cy, m.Right, cy);
                        }
                    }
                }

                // DEBUG TIP: Kapag true ito, tatawagin ulit ng PrintDocument ang PrintPage para sa next page
                e.HasMorePages = idx < rows.Count;
            };

            return doc;
        }

        // Helper pang-format ng pera (hal. 15000 -> "PHP 15,000.00")
        private static string Money(object v)
        {
            return "PHP " + Convert.ToDecimal(v).ToString("N2");
        }

        #endregion

        #region 3. PAYSLIP STRIP RENDERER (GDI+ Drawing ng Bawat Payslip)

        private static void DrawPayslip(Graphics g, Rectangle r, DataRow row)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            // DEBUG TIP: Naka-using block lahat ng Fonts, Brushes, at Pens para walang memory/GDI leak
            using (Font fBrand = new Font("Segoe UI", 12f, FontStyle.Bold))
            using (Font fHead = new Font("Segoe UI", 9f, FontStyle.Bold))
            using (Font fSmall = new Font("Segoe UI", 7.5f))
            using (Font fLabel = new Font("Segoe UI", 8.5f))
            using (Font fBold = new Font("Segoe UI", 8.5f, FontStyle.Bold))
            using (Font fNet = new Font("Segoe UI", 12f, FontStyle.Bold))
            using (Brush bNavy = new SolidBrush(Theme.Navy))
            using (Brush bPrimary = new SolidBrush(Theme.Primary))
            using (Brush bMuted = new SolidBrush(Theme.Muted))
            using (Brush bText = new SolidBrush(Theme.TextDark))
            using (Brush bWhite = new SolidBrush(Color.White))
            using (Brush bTint = new SolidBrush(Theme.PrimaryTint))
            using (Pen pLine = new Pen(Theme.Border))
            using (Pen pBox = new Pen(Theme.BorderStrong, 1f))
            using (StringFormat right = new StringFormat { Alignment = StringAlignment.Far })
            {
                int x = r.Left, y = r.Top, w = r.Width;
                int pad = 10;
                int mid = x + w / 2;

                // --- STEP 1: Outer Border & Navy Header Band ---
                g.DrawRectangle(pBox, x, y, w, r.Height);

                g.FillRectangle(bNavy, x, y, w, 32);
                g.DrawString("OTEGO COMPANY", fBrand, bWhite, x + pad, y + 5);
                g.DrawString("PAYSLIP", fHead, bWhite, new RectangleF(x, y + 9, w - pad, 20), right);

                // --- STEP 2: Employee & Pay Period Details (2 rows, 2 columns) ---
                // DEBUG TIP: Kapag nag-throw ng ArgumentException ("Column '...' does not belong to table"),
                // i-check kung kumpleto ang columns na binabalik ng SQL view na vw_PayrollItems.
                int ty = y + 40;
                g.DrawString("Employee", fSmall, bMuted, x + pad, ty + 1);
                g.DrawString(Convert.ToString(row["FullName"]) + "  (" + Convert.ToString(row["EmpID"]) + ")", fBold, bText, x + pad + 74, ty);

                g.DrawString("Pay period", fSmall, bMuted, mid + pad, ty + 1);
                g.DrawString(Convert.ToString(row["PeriodLabel"]), fBold, bPrimary, mid + pad + 74, ty);

                ty += 17;
                g.DrawString("Department", fSmall, bMuted, x + pad, ty + 1);
                g.DrawString(Convert.ToString(row["DeptName"]) + "  /  " + Convert.ToString(row["PosName"]), fLabel, bText, x + pad + 74, ty);

                g.DrawString("Date printed", fSmall, bMuted, mid + pad, ty + 1);
                g.DrawString(DateTime.Now.ToString("MMM dd, yyyy"), fLabel, bText, mid + pad + 74, ty);

                // --- STEP 3: Table Headers (Left: EARNINGS | Right: DEDUCTIONS) ---
                int colW = w / 2 - pad - 6;
                int leftX = x + pad;
                int rightX = mid + 6;
                int hy = y + 80;

                g.FillRectangle(bTint, leftX, hy, colW, 20);
                g.FillRectangle(bTint, rightX, hy, colW, 20);
                g.DrawString("EARNINGS", fBold, bText, leftX + 6, hy + 3);
                g.DrawString("Amount", fBold, bText, new RectangleF(leftX, hy + 3, colW - 6, 18), right);
                g.DrawString("DEDUCTIONS", fBold, bText, rightX + 6, hy + 3);
                g.DrawString("Amount", fBold, bText, new RectangleF(rightX, hy + 3, colW - 6, 18), right);

                // --- STEP 4: Earnings & Deductions Line Items ---
                decimal basic = Convert.ToDecimal(row["BasicPay"]);
                decimal allow = Convert.ToDecimal(row["Allowance"]);
                decimal ded = Convert.ToDecimal(row["Deductions"]);

                int ry = hy + 22;
                Line(g, "Monthly salary (reference)", Money(row["MonthlySalary"]), leftX, ry, colW, fLabel, bMuted, pLine, right);
                Line(g, "Basic pay (half month)", Money(basic), leftX, ry + 19, colW, fLabel, bText, pLine, right);
                Line(g, "Allowance / Bonus", Money(allow), leftX, ry + 38, colW, fLabel, bText, pLine, right);

                Line(g, "Deductions", Money(ded), rightX, ry, colW, fLabel, bText, pLine, right);

                // Ipakita lang ang DeductionReason kapag merong column nito, may laman, at > 0 ang deduction
                string reason = row.Table.Columns.Contains("DeductionReason") && row["DeductionReason"] != DBNull.Value
                                ? Convert.ToString(row["DeductionReason"]).Trim()
                                : "";
                if (reason.Length > 0 && ded > 0m)
                {
                    g.DrawString("Reason: " + reason, fSmall, bMuted, new RectangleF(rightX + 6, ry + 22, colW - 12, 34));
                }

                // --- STEP 5: Totals Row ---
                int sy = ry + 60;
                g.DrawLine(pBox, leftX, sy, leftX + colW, sy);
                g.DrawLine(pBox, rightX, sy, rightX + colW, sy);
                g.DrawString("Total earnings", fBold, bText, leftX + 6, sy + 3);
                g.DrawString(Money(basic + allow), fBold, bText, new RectangleF(leftX, sy + 3, colW - 6, 18), right);
                g.DrawString("Total deductions", fBold, bText, rightX + 6, sy + 3);
                g.DrawString(Money(ded), fBold, bText, new RectangleF(rightX, sy + 3, colW - 6, 18), right);

                // --- STEP 6: Net Pay Highlight Banner ---
                int ny = sy + 26;
                g.FillRectangle(bNavy, x + pad, ny, w - pad * 2, 30);
                g.DrawString("NET PAY", fHead, bWhite, x + pad + 10, ny + 7);
                g.DrawString(Money(row["NetPay"]), fNet, bWhite, new RectangleF(x + pad, ny + 4, w - pad * 2 - 10, 24), right);

                // --- STEP 7: Signature Lines ---
                int gy = r.Bottom - 22;
                int half = w / 2 - 50;
                g.DrawLine(pBox, x + pad, gy, x + pad + half, gy);
                g.DrawLine(pBox, x + w - pad - half, gy, x + w - pad, gy);
                g.DrawString("Prepared by (Admin)", fSmall, bMuted, x + pad, gy + 2);
                g.DrawString("Received by (Employee)", fSmall, bMuted, x + w - pad - half, gy + 2);
            }
        }

        // Helper para mag-drawing ng isang row item (Label sa kaliwa, Amount sa kanan, thin border sa baba)
        private static void Line(Graphics g, string text, string amount, int x, int y, int w,
                                 Font f, Brush b, Pen line, StringFormat right)
        {
            g.DrawString(text, f, b, x + 6, y + 2);
            g.DrawString(amount, f, b, new RectangleF(x, y + 2, w - 6, 18), right);
            g.DrawLine(line, x, y + 18, x + w, y + 18);
        }

        #endregion
    }
}