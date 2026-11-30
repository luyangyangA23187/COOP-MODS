// 中间层（CoopBridge，源码级编进本模组，见 csproj 的 Compile Include）统一在这个文件里引入，
// 免得 30 多个业务文件各写一行、以后换命名空间要全改。
global using CoopBridge;
