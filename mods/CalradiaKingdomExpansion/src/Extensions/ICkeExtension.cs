using TaleWorlds.Core;

namespace CalradiaKingdomExpansion
{
    /// <summary>
    /// 扩展点接口：后续迁入原版兵种修改、原王国新增兵种或独立玩法规则时实现此接口，
    /// 并在 CkeExtensions.All 中登记，不改动核心启动链。
    /// </summary>
    internal interface ICkeExtension
    {
        string Id { get; }

        void OnSubModuleLoad();

        void OnGameStart(Game game, IGameStarter starter, bool isAuthoritative);

        void OnReset();
    }

    internal static class CkeExtensions
    {
        public static readonly ICkeExtension[] All = new ICkeExtension[0];
    }
}
