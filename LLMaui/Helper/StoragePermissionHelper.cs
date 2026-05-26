#if ANDROID
using Android.OS;
using Android.Content;
using Android.Provider;
#endif

namespace LLMaui.Helper
{
    public static class StoragePermissionHelper
    {
        /// <summary>
        /// 检查是否拥有“所有文件访问权限”
        /// </summary>
        public static bool HasManageExternalStoragePermission()
        {
#if ANDROID
            if (Build.VERSION.SdkInt >= BuildVersionCodes.R) // Android 11 (API 30) 及以上
            {
                return Android.OS.Environment.IsExternalStorageManager;
            }
            // Android 10 及以下不需要这个特定权限，返回 true (但需要传统的存储权限)
            return true;
#else
            return true; // 非 Android 平台默认返回 true
#endif
        }

        /// <summary>
        /// 跳转到系统设置页请求“所有文件访问权限”
        /// </summary>
        public static void RequestAllFilesAccess()
        {
#if ANDROID
            if (Build.VERSION.SdkInt >= BuildVersionCodes.R)
            {
                if (!Android.OS.Environment.IsExternalStorageManager)
                {
                    Android.App.Application.SynchronizationContext.Post(_ =>
                    {
                        var intent = new Intent(Settings.ActionManageAppAllFilesAccessPermission);
                        intent.AddCategory("android.intent.category.DEFAULT");
                        intent.SetData(global::Android.Net.Uri.Parse($"package:{Android.App.Application.Context.PackageName}"));

                        // 添加 Flag 以防在某些非 Activity 上下文中启动报错
                        intent.SetFlags(ActivityFlags.NewTask);

                        Android.App.Application.Context.StartActivity(intent);
                    }, null);
                }
            }
#endif
        }
    }
}
