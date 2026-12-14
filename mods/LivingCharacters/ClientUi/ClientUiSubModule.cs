using System;
using System.IO;
using Bannerlord.UIExtenderEx.Attributes;
using TaleWorlds.MountAndBlade;

namespace LivingCharacters.ClientUi
{
    /// <summary>客户端 UI 卫星的入口。只有客户端会加载这个 DLL（SubModule.xml 里标了 DedicatedServerType=none）。</summary>
    public sealed class ClientUiSubModule : MBSubModuleBase
    {
        // 编译期绑定 UIExtenderEx；这行在客户端才会执行（服务端不加载本 DLL）。
        private static readonly Type[] RequiredAssemblies = { typeof(PrefabExtensionAttribute) };

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();
            try
            {
                int count = RequiredAssemblies?.Length ?? 0;
                string dir = Path.GetDirectoryName(typeof(ClientUiSubModule).Assembly.Location) ?? ".";
                File.AppendAllText(Path.Combine(dir, "client-ui.log"),
                    DateTime.Now.ToString("HH:mm:ss") + " client-ui loaded, uiextender-types=" + count + Environment.NewLine);
            }
            catch (Exception)
            {
                // 日志失败不影响游戏
            }
        }
    }
}
