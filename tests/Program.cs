using Zachet;
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
var root=Directory.CreateTempSubdirectory();
void Check(bool ok){if(!ok) throw new Exception("Test failed");}
void Reject<T>(Action action) where T:Exception
{
    try{action();}catch(T){return;}
    throw new Exception("Expected "+typeof(T).Name);
}
try {
    string src=Path.Combine(root.FullName,"subjects.json");
    string folder=Path.Combine(root.FullName,"Data");
    const string a="Test пароль № 1", b="Другой тестовый пароль";
    const string legacy="""[{"Name":"WPF","Color":2,"Grade":"5","Finished":true,"Works":[{"Name":"ПР 1","Due":"2027-01-15","Done":true,"Submitted":true}]}]""";
    File.WriteAllText(src,legacy);
    var data=Store.Import(src);
    Check(Subject.Percent(0,0)==0 && Subject.Percent(2,3)==66.7m && Subject.Percent(2999,3000)<100);
    using(var store=new Store(folder))
    {
        Check(!store.Exists);
        Reject<ArgumentException>(()=>store.SetProfile("Иван","","short",data,true));
        store.SetProfile("Иван","",a,data,true);
        store.Lock();
        Reject<InvalidOperationException>(()=>store.Load());
        Reject<CryptographicException>(()=>store.Unlock("wrong"));
        var item=store.Unlock(a).Single();
        Check(item.Finished && item.CanFinish && item.Grade=="5" && item.Progress=="1 из 1 (100%)");
        Check(item.Works[0].Due=="2027-01-15" && item.Color==2 && item.Works[0].Name=="ПР 1");
        data[0].Works.Add(new Work{Name="ПР 2",Done=true});
        store.Save(data,false);
        Check(!data[0].Finished && !data[0].CanFinish && data[0].Progress=="1 из 2 (50%)");
        Reject<ArgumentException>(()=>store.SetProfile("А","incorrect",b,data,false));
        store.SetProfile("Иван С.",a,"",data,false);
        store.SetProfile("Иван С.",a,b,data,false);
    }
    Check(File.ReadAllText(src)==legacy);
    var moved=Path.Combine(root.FullName,"другой путь");
    Directory.Move(folder,moved);
    var path=Path.Combine(moved,"planner.dat");
    using(var store=new Store(moved))
    {
        Check(store.Name=="Иван С." && !store.DarkTheme);
        Reject<CryptographicException>(()=>store.Unlock(a));
        Check(store.Unlock(b).Single().Count==1);
        Check(!File.ReadAllText(path).Contains("WPF"));
    }
    File.WriteAllText(path,"{");
    using(var store=new Store(moved))
    {
        Check(store.UsingBackup);
        Reject<CryptographicException>(()=>store.Unlock(a));
        var list=store.Unlock(b);
        Check(list.Single().Works.Count==2);
        store.Save(list,true);
        Check(!store.UsingBackup);
    }
    using(var store=new Store(moved)) Check(store.DarkTheme && store.Unlock(b).Single().Name=="WPF");
    Console.WriteLine("PASS");
} finally {root.Delete(true);}
