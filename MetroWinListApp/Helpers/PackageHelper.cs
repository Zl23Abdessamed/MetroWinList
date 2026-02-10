using System.Runtime.InteropServices;
using System.Text;

namespace MetroWinListApp.Helpers
{
    public class PackageHelper
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern int GetCurrentPackageFullName(ref int packageFullNameLength, [Out] StringBuilder packageFullName);

        public static bool IsPackaged
        {
            get
            {
                int length = 0;
                StringBuilder sb = new StringBuilder(0);
                int result = GetCurrentPackageFullName(ref length, sb);

                // 15841 is the error code for APPMODEL_ERROR_NO_PACKAGE
                return result != 15841;
            }
        }
    }
}
