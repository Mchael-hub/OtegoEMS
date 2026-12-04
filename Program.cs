using System;
using System.Windows.Forms;

namespace OtegoEMS
{
    
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Theme.Use("Blue");   
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

           
            while (true)
            {
                using (frmLogin login = new frmLogin())
                {
                    if (login.ShowDialog() != DialogResult.OK)
                        break;
                }

                bool loggedOut;
                using (frmMain main = new frmMain())
                {
                    Application.Run(main);
                    loggedOut = main.LoggedOut;
                }

                if (!loggedOut)
                    break;
            }
        }
    }
}