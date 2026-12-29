using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;

namespace Zachet
{
    public partial class Planner
    {
        void Login()
        {
            store.Lock();
            subjects=null; current=null; openGrade=null;
            page=null; scroll=null; settings=false;
            Account(false);
        }

        void ProfileBar()
        {
            page.Children.Add(Box(Row(Stack(Text("Профиль",13,Muted),Text(store.Name,19,Ink,true)),
                Btn("Имя и пароль",()=>Account(true)))));
        }

        void Account(bool edit)
        {
            bool first=!store.Exists;
            buttonStyle=CreateButtonStyle();
            Background=Paint("#F4F5FA");
            var form=Stack();
            var logo=new StackPanel { Orientation=Orientation.Horizontal, Margin=new Thickness(0,0,0,20) };
            logo.Children.Add(new Image {Source=Icon, Width=38, Height=38, Margin=new Thickness(0,0,12,0)});
            logo.Children.Add(Text("Зачёт",22,Ink,true));
            form.Children.Add(logo);
            form.Children.Add(Text(edit?"Имя и пароль":first?"Первый запуск":$"С возвращением, {store.Name}!",25,Ink,true));
            var note=Text(edit?"Оставь новый пароль пустым, чтобы изменить только имя.":
                first?"Имя появится на экране входа. Пароль от 8 символов. Без него восстановить данные нельзя.":
                "Введи пароль, чтобы открыть свои предметы.",14,Muted);
            note.Margin=new Thickness(0,8,0,5);
            form.Children.Add(note);

            void Field(string label,Control field)
            {
                var caption=Text(label,13,Ink,true);
                caption.Margin=new Thickness(0,12,0,5);
                form.Children.Add(caption);
                field.Padding=new Thickness(10,8,10,8);
                field.Background=Paint("#EEF0F8");
                field.Foreground=Paint(Ink);
                field.BorderThickness=new Thickness(1);
                field.BorderBrush=Paint("#ECEEF5");
                AutomationProperties.SetName(field,label);
                form.Children.Add(field);
            }
            var name=new TextBox {Text=store.Name??"",MaxLength=40,CaretBrush=Paint(Ink)};
            PasswordBox Password() => new PasswordBox {CaretBrush=Paint(Ink),MaxLength=256};
            var currentPassword=Password();
            var password=Password();
            var confirmation=Password();
            if(first||edit) Field("Имя",name);
            if(edit) Field("Текущий пароль",currentPassword);
            Field(edit?"Новый пароль":"Пароль",password);
            if(first||edit) Field("Повтори пароль",confirmation);

            string oldPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Zachet","subjects.json");
            var import=new CheckBox { Content="Перенести предметы и тему с этого ПК",Foreground=Paint(Ink),
                Margin=new Thickness(0,16,0,0),VerticalContentAlignment=VerticalAlignment.Center };
            if(first && File.Exists(oldPath)) form.Children.Add(import);
            if(store.UsingBackup) form.Children.Add(Text("Открывается резервная копия. Проверь последние изменения.",14,"#BB3541"));
            var error=Text("",14,"#BB3541");
            error.Margin=new Thickness(0,10,0,10);
            form.Children.Add(error);
            void Submit()
            {
                try
                {
                    if(first||edit)
                    {
                        if(password.Password!=confirmation.Password)
                            throw new ArgumentException("Пароли не совпадают.");
                        bool migrate=first && import.IsChecked==true;
                        var data=edit?subjects:migrate?Store.Import(oldPath):new List<Subject>();
                        store.SetProfile(name.Text,currentPassword.Password,password.Password,data,
                            migrate?File.Exists(oldPath+".dark"):dark);
                        subjects=data;
                    }
                    else subjects=store.Unlock(password.Password);
                    password.Clear(); confirmation.Clear(); currentPassword.Clear();
                    dark=store.DarkTheme;
                    ApplyCaption(this);
                    Go(null,edit);
                }
                catch(CryptographicException)
                {
                    error.Text="Неверный пароль или файл данных повреждён.";
                    password.Clear(); password.Focus();
                }
                catch(Exception ex) {error.Text=ex.Message;}
            }
            var enter=Btn(edit?"Сохранить":first?"Создать профиль":"Войти",Submit,true);
            enter.IsDefault=true;
            form.Children.Add(enter);
            if(edit)
            {
                var back=Btn("Отмена",()=>Go(null,true));
                back.Margin=new Thickness(0,8,0,0);
                form.Children.Add(back);
            }
            var panel=Box(form,White,30);
            panel.Width=440;
            panel.HorizontalAlignment=HorizontalAlignment.Center;
            panel.VerticalAlignment=VerticalAlignment.Center;
            panel.Margin=new Thickness(0,22,0,22);
            panel.Loaded+=(s,e)=>{if(first||edit) name.Focus(); else password.Focus();};
            Content=new ScrollViewer { Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                VerticalContentAlignment=VerticalAlignment.Center,HorizontalContentAlignment=HorizontalAlignment.Stretch };
        }
    }
}
