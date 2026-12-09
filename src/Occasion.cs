namespace Bongtu
{
    internal sealed class Occasion
    {
        readonly string label;
        public readonly string Text;

        Occasion(string label, string text)
        {
            this.label = label;
            Text = text;
        }

        public override string ToString()
        {
            return Text.Length == 0 ? label : label + " (" + Text + ")";
        }

        public static readonly Occasion Custom = new Occasion("직접 입력", "");
        public static readonly Occasion[] Options = {
            new Occasion("결혼 · 축결혼", "祝結婚"),
            new Occasion("장례 · 부의", "賻儀"),
            new Occasion("장례 · 근조", "謹弔"),
            new Occasion("출산 · 축출산", "祝出産"),
            new Occasion("환갑 · 축환갑", "祝還甲"),
            new Occasion("칠순 · 축고희", "祝古稀"),
            new Occasion("개업 · 축개업", "祝開業"),
            new Occasion("승진 · 축승진", "祝昇進"),
            new Occasion("입학 · 축입학", "祝入學"),
            new Occasion("졸업 · 축졸업", "祝卒業"),
            Custom
        };
    }
}
