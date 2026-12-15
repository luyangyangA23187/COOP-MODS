using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;

namespace CoopQuest
{
    /// <summary>
    /// 客户端只读显示任务：内容由服务端文档提供，不保存、不推进游戏规则。
    /// 只用原版任务日志界面展示标题、描述与一条进度目标。
    /// </summary>
    internal sealed class CoopQuestDisplay : QuestBase
    {
        private readonly TextObject _title;
        public readonly QuestRecord Record;

        public CoopQuestDisplay(string questId, Hero questGiver, QuestRecord record)
            : base(questId, questGiver, CampaignTime.Never, 0)
        {
            Record = record;
            _title = MakeText(record.Title);

            if (!string.IsNullOrEmpty(record.Body))
            {
                AddLog(MakeText(record.Body), true);
            }

            if (!string.IsNullOrEmpty(record.Objective))
            {
                if (record.Max > 0)
                {
                    AddDiscreteLog(TextObject.GetEmpty(), MakeText(record.Objective), record.Current, record.Max, null, true);
                }
                else
                {
                    AddLog(MakeText(record.Objective), true);
                }
            }
        }

        public override TextObject Title
        {
            get { return _title; }
        }

        public override bool IsRemainingTimeHidden
        {
            get { return true; }
        }

        protected override void SetDialogs()
        {
        }

        protected override void InitializeQuestOnGameLoad()
        {
        }

        private static TextObject MakeText(string value)
        {
            return new TextObject("{=!}" + (value ?? string.Empty));
        }
    }
}
