using static DoroCursor.WindowQA;
namespace DoroCursor;

internal static partial class LocaleTests
{
    internal static void Layout(SettingsWindow w,UiLanguage language,StreamWriter report)
    {
        string L(string text)=>TextCatalog.Fmt(language,text);
        float minCard=float.MaxValue,minTrigger=float.MaxValue,minDetail=float.MaxValue;
        int screens=0,count=0;
        foreach(var area in WorkAreas)
        foreach(var dpi in Dpis)
        foreach(bool fill in new[]{false,true})
        {
            screens++;
            w.ShowActions(false);
            w.LayoutScreen(area,dpi,fill);
            float scale=w.UiScale;
            Check(w.LanguageSlot==w.Picker.Bounds&&w.RightPane.Contains(w.LanguageSlot),"Language slot");
            var general=w.PageControls.ToArray();
            var fields=general.OfType<SettingsField>().OrderBy(field=>field.TabIndex).ToArray();
            Check(fields.Length==8&&fields[^1].TabIndex>w.Picker.TabIndex&&fields[^2].TabIndex<w.Picker.TabIndex,"Language tab order");
            for(int i=0;i<fields.Length;i++)
            {
                var f=fields[i];int index=SettingsField.Order[i];
                Check(!f.Bounds.IntersectsWith(w.Picker.Bounds)&&f.AccessibleDescription==f.Display,"Label touch area or stale value");
                if(index==SettingsField.Dot)
                {
                    Check(f.Text.Contains(L("显示点击小白点"))&&f.Text.Contains(L("拉长时在叶子端")),"Missing marker information");
                    var a=TypeFit.Measure(language,f.DotTitle,f.LabelSize,true);
                    var b=TypeFit.Measure(language,f.DotHint,f.HintSize,false);
                    Check((f.SplitDotLabel?Math.Max(a.Width,b.Width):a.Width+b.Width)<f.Width/scale-57,"Marker too wide");
                    Check((f.SplitDotLabel?a.Height+b.Height:Math.Max(a.Height,b.Height))<=f.Height/scale,"Marker too tall");
                }
                else
                {
                    Check(f.AccessibleName==L(SettingsField.Names[index]),"Field name "+index);
                    var a=TypeFit.Measure(language,f.Text,f.LabelSize,true);
                    float extra=index switch
                    {
                        SettingsField.Startup=>60, SettingsField.Reset=>38,
                        _=>TypeFit.Measure(language,f.Display,f.LabelSize,true).Width+12
                    };
                    Check(a.Width+extra<f.Width/scale&&a.Height<f.Height/scale,"Field too wide "+f.Text);
                }
            }
            w.Picker.Command(Keys.Enter);
            Check(w.Picker.Expanded&&w.RightPane.Contains(w.Picker.Bounds),"Picker off pane");
            w.Picker.Command(Keys.Escape);
            w.ShowActions(true);
            foreach(var cmd in w.PageControls.OfType<SettingsCommand>())
            {
                Check(w.ClientRectangle.Contains(cmd.Bounds),"Command clipped");
                if(cmd.TabIndex is >=10 and <30)continue;
                var size=TypeFit.Measure(language,cmd.Text,cmd.LabelSize,true);
                Check(size.Width<=cmd.LabelWidth&&size.Height<=cmd.Height/scale,"Command lettering "+cmd.Text);
            }
            var cards=w.PageControls.OfType<SettingsCommand>().Where(c=>c.TabIndex is >=10 and <30).OrderBy(c=>c.TabIndex).ToArray();
            Check(cards.Length==12,"Card count");
            for(int i=0;i<HandGallery.First+ActionDemo.PerGroup;i++)
            {
                var item=ActionCatalog.Get(language,i);
                var card=cards[i%12];
                var px=card.CardSize(item.Name);
                var size=TypeFit.Measure(language,item.Name,px,true);
                Check(size.Width<card.LabelWidth&&size.Height<=card.Height/scale-card.ThumbnailBottom,"Card overflow "+item.Name);
                var text=w.InstructionText(i);
                Check(w.RightPane.Contains(text.How)&&w.RightPane.Contains(text.Detail)&&
                    text.How.Bottom<=text.Detail.Top&&!cards.Any(c=>c.Bounds.IntersectsWith(text.How)),"Instruction placement "+item.Name);
                Check(text.Trigger.Height<=text.How.Height&&text.Trigger.Width<=text.How.Width&&
                    text.Result.Height<=text.Detail.Height&&text.Result.Width<=text.Detail.Width,"Instruction overflow "+item.Name);
                minTrigger=Math.Min(minTrigger,text.Trigger.Size/scale);
                minDetail=Math.Min(minDetail,text.Result.Size/scale);
                minCard=Math.Min(minCard,px);
                count++;
            }
        }
        w.ShowActions(false);
        report.WriteLine($"{language}: {screens} layouts, {count} actions. Minimum text size (logical px): card {minCard:F2}, trigger {minTrigger:F2}, result {minDetail:F2}.");
        report.Flush();
    }
}
