namespace DigitalHuman
{
    public static class PortraitLibrary
    {
        public static readonly string[] Names = { "霜白", "赤铜", "靛蓝" };
        public readonly struct Expert
        {
            public readonly string Library, Title, Subject, Example;
            public Expert(string library, string title, string subject, string example)
            {
                Library=library;
                Title=title;
                Subject=subject;
                Example=example;
            }
        }

        public static readonly Expert[] Experts = {
            new Expert("school","校务管理专家","校务管理","教师调课需要提交哪些信息？"),
            new Expert("game","游戏开发面试官","游戏开发","如何减少 Unity 的 GC 分配？"),
            new Expert("career","就业指导老师","就业辅导","面试时怎样介绍项目经历？")
        };
        public static readonly Stage[] Stages = {
            new Stage("极光","236878","fff1dc","51f8f2"),
            new Stage("日落","bc643e","ffe3bc","ffad65"),
            new Stage("星夜","4c408a","ffd5f4","8fa4ff")
        };
    }
}
