using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Automation;

namespace Zachet
{
    public partial class Planner : Window
    {
        const string Ink="#202640", Muted="#5C657C", Accent="#5545CF", Green="#137149", White="#FFFFFF";
        readonly string[] colors = {Accent,"#2673CC","#00867E","#349346","#DE7A19","#D54B54","#BC4789","#64748B"};
        readonly string[] names = {"Фиолетовый","Синий","Бирюзовый","Зелёный","Оранжевый","Красный","Розовый","Серый"};
        readonly Store store;
        List<Subject> subjects;
        Subject current;
        bool settings;
        StackPanel page;
        ScrollViewer scroll;

        static bool dark;
        Subject openGrade;
        static readonly Dictionary<string,string> night = new Dictionary<string,string>
        {
            [Ink]="#F2F4FF", [Muted]="#B8C0D6", [White]="#232739", [Green]="#81EAC0",
            ["#F4F5FA"]="#151824", ["#EEF0F8"]="#353A52", ["#303652"]="#EAEDFF",
            ["#ECEEF5"]="#424761", ["#DDF6E8"]="#163B35", ["#BB3541"]="#FF97A1",
            ["#AB3146"]="#FFADB7", ["#FFF0F1"]="#492937"
        };
        static Brush Paint(string hex) => (Brush)new BrushConverter().ConvertFromString(
            dark && night.TryGetValue(hex,out var replacement) ? replacement : hex);
        void ToggleTheme()
        {
            try { store.Save(subjects,!dark); }
            catch(Exception ex) { MessageBox.Show(this,ex.Message,"Не удалось сохранить тему"); return; }
            dark = !dark;
            Render(true);
            ApplyCaption(this);
        }
        ComboBox GradeList(Subject subject)
        {
            var grade = new ComboBox { Width=125, Padding=new Thickness(7,5,4,5),
                ItemsSource=new[]{"Оценка…","5","4","3","2","1","Зачёт","Незачёт"},
                ToolTip="Итоговая оценка" };
            AutomationProperties.SetName(grade,"Итоговая оценка по предмету " + subject.Name);
            grade.SelectedItem=subject.Grade;
            if(grade.SelectedIndex<0) grade.SelectedIndex=0;
            grade.SelectionChanged+=(sender,args)=>{
                if(grade.SelectedIndex<0) return;
                subject.Grade=grade.SelectedIndex==0 ? null : (string)grade.SelectedItem;
                Commit();
            };
            if(openGrade==subject)
            {
                openGrade=null;
                grade.Loaded+=(sender,args)=>{
                    grade.BringIntoView();
                    grade.Focus();
                    grade.IsDropDownOpen=true;
                };
            }
            return grade;
        }
        static TextBlock Text(string value, double size=14, string color=Ink, bool bold=false) =>
            new TextBlock { Text=value, FontSize=size, Foreground=Paint(color), TextWrapping=TextWrapping.Wrap,
                FontWeight=bold ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment=VerticalAlignment.Center };
        static StackPanel Stack(params UIElement[] elements)
        {
            var p=new StackPanel();
            foreach(var e in elements) p.Children.Add(e);
            return p;
        }
        static DockPanel Row(UIElement left, params FrameworkElement[] right)
        {
            var row=new DockPanel();
            foreach(var item in right.Reverse())
            {
                DockPanel.SetDock(item,Dock.Right);
                item.Margin=new Thickness(12,0,0,0);
                item.VerticalAlignment=VerticalAlignment.Center;
                row.Children.Add(item);
            }
            row.Children.Add(left);
            return row;
        }
        static Border Box(UIElement content,string color=White,int padding=20) =>
            new Border { Background=Paint(color), CornerRadius=new CornerRadius(14), Padding=new Thickness(padding),
                Child=content, Margin=new Thickness(0,0,0,12) };
        // Create the style once, before the first screen is rendered.
        Style buttonStyle;
        static Style CreateButtonStyle()
        {
            var style = new Style(typeof(Button));
            style.Setters.Add(new Setter(Control.BackgroundProperty, Paint("#EEF0F8")));
            style.Setters.Add(new Setter(Control.ForegroundProperty, Paint("#303652")));
            style.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
            style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(16, 10, 16, 10)));
            style.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand));

            var border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            var content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(ContentPresenter.ContentProperty, new TemplateBindingExtension(ContentControl.ContentProperty));
            content.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            content.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            border.AppendChild(content);
            var template = new ControlTemplate(typeof(Button)) { VisualTree = border };
            style.Setters.Add(new Setter(Control.TemplateProperty, template));

            void Fade(DependencyProperty property, bool value, double opacity)
            {
                var trigger = new Trigger { Property = property, Value = value };
                trigger.Setters.Add(new Setter(OpacityProperty, opacity));
                style.Triggers.Add(trigger);
            }
            Fade(IsMouseOverProperty, true, .79);
            Fade(Button.IsPressedProperty, true, .6);
            Fade(IsEnabledProperty, false, .44);
            return style;
        }

        Button Btn(string name, Action click, bool primary=false)
        {
            var b=new Button { Content=name, Style=buttonStyle, VerticalAlignment=VerticalAlignment.Center };
            if(primary){ b.Background=Paint(Accent); b.Foreground=Brushes.White; }
            b.Click+=(s,e)=>click();
            return b;
        }
        CheckBox Check(string label,bool value,Action<bool> apply)
        {
            var c=new CheckBox { Content=label, IsChecked=value, VerticalContentAlignment=VerticalAlignment.Center,
                Foreground=Paint(Ink), Cursor=Cursors.Hand, Padding=new Thickness(5,2,2,2) };
            c.Click+=(s,e)=>{ apply(c.IsChecked==true); Commit(); };
            return c;
        }
        public Planner(Store storage)
        {
            store=storage;
            Closed+=(s,e)=>store.Dispose();
            Title="Зачёт";
            dark=store.DarkTheme;
            SourceInitialized+=(s,e)=>ApplyCaption(this);
            using(var stream=typeof(Planner).Assembly.GetManifestResourceStream("Zachet.ico"))
            {
                if(stream!=null)
                {
                    var frames=new IconBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames;
                    Icon=frames.OrderBy(f=>Math.Abs(f.PixelWidth-64)).First();
                }
            }
            Width=Math.Min(1020,SystemParameters.WorkArea.Width);
            Height=Math.Min(730,SystemParameters.WorkArea.Height);
            MinWidth=740; MinHeight=460;
            FontFamily=new FontFamily("Segoe UI"); FontSize=14;
            Language=XmlLanguage.GetLanguage("ru-RU");
            Background=Paint("#F4F5FA");
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            UseLayoutRounding=true;
            Login();
        }

        void Commit()
        {
            try { store.Save(subjects); }
            catch(Exception ex)
            {
                MessageBox.Show(this,"Изменение не сохранено.\n"+ex.Message,"Ошибка записи");
                try
                {
                    int index=current==null ? -1 : subjects.IndexOf(current);
                    subjects=store.Load();
                    current=index>=0 && index<subjects.Count ? subjects[index] : null;
                }
                catch { Close(); return; }
            }
            Render(true);
        }
        double subjectsOffset;
        void Go(Subject subject=null,bool manage=false)
        {
            bool returning=current!=null && subject==null && !manage;
            if(subject!=null && current==null && !settings)
                subjectsOffset=scroll.VerticalOffset;
            current=subject; settings=manage; Render();
            if(returning) scroll.ScrollToVerticalOffset(subjectsOffset);
        }
        void Render(bool keep=false)
        {
            double offset=keep ? scroll.VerticalOffset : 0;
            var root=new DockPanel();
            Background=Paint("#F4F5FA");
            buttonStyle=CreateButtonStyle();
            var brand=new StackPanel { Orientation=Orientation.Horizontal };
            brand.Children.Add(new Image { Source=Icon, Width=36, Height=36, Margin=new Thickness(0,0,10,0) });
            brand.Children.Add(Text("Зачёт",24,Ink,true));
            var theme=Btn(dark?"\uE706":"\uE708",ToggleTheme);
            theme.FontFamily=new FontFamily("Segoe MDL2 Assets");
            theme.FontSize=19;
            theme.Width=theme.Height=40;
            theme.Padding=new Thickness(0);
            theme.ToolTip=dark?"Включить светлую тему":"Включить тёмную тему";
            AutomationProperties.SetName(theme,(string)theme.ToolTip);
            var top=Row(brand,theme,Btn("Мои предметы",()=>Go(),!settings),Btn("Настройки",()=>Go(null,true),settings),Btn("Выйти",Login));
            var header=new Border { Child=top, Background=Paint(White), Padding=new Thickness(32,16,32,16) };
            DockPanel.SetDock(header,Dock.Top); root.Children.Add(header);
            page=new StackPanel { Margin=new Thickness(32,28,32,30), MaxWidth=1120 };
            scroll=new ScrollViewer { Content=page, VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled };
            root.Children.Add(scroll);
            Content=root;
            if(settings) { ProfileBar(); Subjects(true); }
            else if(current==null) Subjects(false);
            else Works();
            scroll.ScrollToVerticalOffset(offset);
        }
        void Heading(string title,string subtitle,Button action)
        {
            var sub=Text(subtitle,14,Muted); sub.Margin=new Thickness(0,6,0,0);
            var row=Row(Stack(Text(title,29,Ink,true),sub),action==null ? new FrameworkElement[0] : new FrameworkElement[]{action});
            row.Margin=new Thickness(0,0,0,24);
            page.Children.Add(row);
        }
        void Subjects(bool manage)
        {
            int total=subjects.Sum(s=>s.Works.Count), done=subjects.Sum(s=>s.Count);
            Heading(manage?"Настройки":"Мои предметы",manage?"Названия и цвета предметов":
                $"Предметов — {subjects.Count}     •     Выполнено и сдано — {done} из {total} ({Subject.Percent(done,total):0.#}%)",manage ? Btn("+  Предмет",()=>Edit(),true) : null);
            if(subjects.Count==0)
            {
                if(!manage)
                    Empty("Пока нет предметов","Добавь первый предмет в настройках.",Btn("Перейти в настройки",()=>Go(null,true),true));
                else Empty("Добавь первый предмет","Например, «Веб-разработка» или «Программирование на C#».",Btn("Добавить предмет",()=>Edit(),true));
                return;
            }
            foreach(var subject in subjects.OrderBy(s=>s.Finished))
            {
                string color=colors[Math.Max(0,Math.Min(subject.Color,colors.Length-1))];
                var label=Text(subject.Name,19,Ink,true);
                var info=Stack(label);
                if(!manage)
                {
                    var next=subject.Works.Where(w=>!w.Complete && !string.IsNullOrEmpty(w.Due)).OrderBy(w=>w.Due).FirstOrDefault();
                    var line=Text($"Готово — {subject.Progress}"+(next==null?"":"     •     "+Deadline(next)),13,Muted);
                    line.Margin=new Thickness(0,4,0,9);
                    info.Children.Add(line);
                    info.Children.Add(new ProgressBar { Height=5,Maximum=Math.Max(1,subject.Works.Count),Value=subject.Count,
                        Foreground=Paint(color),Background=Paint("#ECEEF5"),BorderThickness=new Thickness(0) });
                }
                var mark=new Border { Width=7,CornerRadius=new CornerRadius(4),Background=Paint(color),Margin=new Thickness(0,0,16,0) };
                var body=new DockPanel(); body.Children.Add(mark); body.Children.Add(info);
                if(!manage)
                {
                    body.Cursor=Cursors.Hand;
                    body.Background=Brushes.Transparent;
                    body.MouseLeftButtonUp+=(s,e)=>Go(subject);
                }
                var status=Check("Курс завершён",subject.Finished,v=>{
                    subject.Finished=v;
                    openGrade=v ? subject : null;
                });
                status.IsEnabled=subject.CanFinish;
                if(!status.IsEnabled)
                {
                    status.Opacity=0.65;
                    status.ToolTip=subject.Works.Count==0 ? "Сначала добавь работу." :
                        "Для завершения курса отметь «Сделана» и «Сдана» у всех работ.";
                    ToolTipService.SetShowOnDisabled(status,true);
                }
                var open=Btn("Открыть  →",()=>Go(subject));
                var lineRow=manage ? Row(body,Btn("Изменить",()=>Edit(subject)),Delete("предмет «"+subject.Name+"» и все его работы",()=>subjects.Remove(subject)))
                    : subject.Finished ? Row(body,status,GradeList(subject),open) : Row(body,status,open);
                page.Children.Add(Box(lineRow));
            }
        }
        Button Delete(string what,Action remove)
        {
            var b=Btn("Удалить",()=>{
                if(MessageBox.Show(this,"Удалить "+what+"?","Подтверждение",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes)
                { remove(); Commit(); }
            });
            b.Foreground=Paint("#AB3146"); b.Background=Paint("#FFF0F1");
            return b;
        }
        void Empty(string title,string detail,Button action)
        {
            var hint=Text(detail,15,Muted); hint.Margin=new Thickness(0,8,0,20);
            action.HorizontalAlignment=HorizontalAlignment.Left;
            page.Children.Add(Box(Stack(Text(title,21,Ink,true),hint,action),White,32));
        }
        static string Deadline(Work w)
        {
            if(!DateTime.TryParseExact(w.Due,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date)) return "Без срока";
            if(!w.Complete && date<DateTime.Today) return "Просрочено · "+date.ToString("dd.MM.yyyy");
            if(!w.Complete && date==DateTime.Today) return "Сдать сегодня";
            return "До "+date.ToString("dd.MM.yyyy");
        }
        void Works()
        {
            var back=Btn("←  Назад",()=>Go());
            back.HorizontalAlignment=HorizontalAlignment.Left;
            back.Margin=new Thickness(0,0,0,14);
            back.ToolTip="Вернуться к списку предметов";
            page.Children.Add(back);
            Heading(current.Name,$"Выполнено и сдано — {current.Progress}",Btn("+  Работа",()=>Edit(current,null,true),true));
            if(current.Works.Count==0)
                Empty("Здесь будут твои работы","Срок сдачи можно указать сразу или добавить позже.",Btn("Добавить работу",()=>Edit(current,null,true),true));
            foreach(var w in current.Works)
            {
                string due=Deadline(w);
                var date=Text(due,13,w.Complete?Green:due.StartsWith("Просрочено")?"#BB3541":Muted);
                date.Margin=new Thickness(0,4,0,0);
                var name=Stack(Text(w.Name,17,w.Complete?Green:Ink,true),date);
                var row=Row(name,Check("Сделана",w.Done,v=>w.Done=v),Check("Сдана",w.Submitted,v=>w.Submitted=v),
                    Btn("Изменить",()=>Edit(current,w,true)),Delete("работу «"+w.Name+"»",()=>current.Works.Remove(w)));
                page.Children.Add(Box(row,w.Complete?"#DDF6E8":White,16));
            }
        }
        void Edit(Subject subject=null, Work work=null, bool isWork=false)
        {
            bool add=isWork ? work==null : subject==null;
            string title=isWork ? (add?"Новая работа":"Изменить работу") : (add?"Новый предмет":"Изменить предмет");
            var dialog=new Window { Owner=this, Title=title, Width=470, SizeToContent=SizeToContent.Height,
                WindowStartupLocation=WindowStartupLocation.CenterOwner, ResizeMode=ResizeMode.NoResize,
                Background=Paint(White), FontSize=15, Language=Language, ShowInTaskbar=false };
            var input=new TextBox { Background=Paint("#EEF0F8"), Foreground=Paint(Ink), CaretBrush=Paint(Ink), Text=(isWork?work?.Name:subject?.Name)??"", Padding=new Thickness(9),
                MaxLength=200, Margin=new Thickness(0,6,0,18) };
            var form=Stack(Text(title,23,Ink,true),new Border { Height=18 }, Text("Название"),input);
            form.Margin=new Thickness(26);
            var palette=new ComboBox { Padding=new Thickness(8),Margin=new Thickness(0,7,0,0) };
            var picker=new DatePicker { Language=Language,FirstDayOfWeek=DayOfWeek.Monday,
                SelectedDateFormat=DatePickerFormat.Short,Padding=new Thickness(6),VerticalAlignment=VerticalAlignment.Center };
            if(isWork)
            {
                if(DateTime.TryParseExact(work?.Due,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date))
                    picker.SelectedDate=date;
                form.Children.Add(Text("Срок сдачи (необязательно)"));
                var dates=Row(picker,Btn("Без срока",()=>{ picker.SelectedDate=null; picker.Text=""; }));
                dates.Margin=new Thickness(0,7,0,0);
                form.Children.Add(dates);
            }
            else
            {
                form.Children.Add(Text("Цвет предмета"));
                for(int i=0;i<colors.Length;i++)
                {
                    var item=new StackPanel { Orientation=Orientation.Horizontal };
                    item.Children.Add(new Border { Background=Paint(colors[i]),Width=17,Height=17,
                        CornerRadius=new CornerRadius(3),Margin=new Thickness(2,3,10,3) });
                    item.Children.Add(new TextBlock { Text=names[i], Foreground=Brushes.Black, VerticalAlignment=VerticalAlignment.Center });
                    palette.Items.Add(item);
                }
                palette.SelectedIndex=subject!=null && subject.Color>=0 && subject.Color<colors.Length ? subject.Color : subjects.Count%colors.Length;
                form.Children.Add(palette);
            }
            var cancel=Btn("Отмена",()=>dialog.DialogResult=false); cancel.IsCancel=true;
            var save=Btn(add?"Добавить":"Сохранить",()=>{
                string name=input.Text.Trim();
                if(name.Length==0){ input.Focus(); return; }
                if(isWork)
                {
                    var entry=work??new Work();
                    entry.Name=name;
                    entry.Due=picker.SelectedDate?.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
                    if(add) subject.Works.Insert(0,entry);
                }
                else
                {
                    var entry=subject??new Subject();
                    entry.Name=name; entry.Color=palette.SelectedIndex;
                    if(add) subjects.Insert(0,entry);
                }
                dialog.DialogResult=true;
            },true);
            save.IsDefault=true;
            save.IsEnabled=!string.IsNullOrWhiteSpace(input.Text);
            input.TextChanged+=(s,e)=>save.IsEnabled=!string.IsNullOrWhiteSpace(input.Text);
            var actions=Row(new Border(),cancel,save);
            actions.Margin=new Thickness(0,26,0,0);
            form.Children.Add(actions);
            dialog.Content=form;
            dialog.Loaded+=(s,e)=>{ input.Focus(); input.SelectAll(); };
            dialog.SourceInitialized+=(s,e)=>ApplyCaption(dialog);
            if(dialog.ShowDialog()==true)
            {
                if(add) scroll.ScrollToTop();
                Commit();
                if(add) scroll.ScrollToTop();
            }
        }
    }
}
