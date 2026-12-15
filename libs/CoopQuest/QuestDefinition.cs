namespace CoopQuest
{
    /// <summary>宿主模组注册的任务模板；Id 在服务端与客户端保持一致。</summary>
    public sealed class QuestDefinition
    {
        public string Id;
        public string Title;
        public string Body;
        public string Objective;
        public int MaxProgress;

        public QuestDefinition(string id, string title, string body, string objective, int maxProgress = 1)
        {
            Id = id;
            Title = title;
            Body = body;
            Objective = objective;
            MaxProgress = maxProgress;
        }
    }
}
