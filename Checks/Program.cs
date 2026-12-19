using Transport;
using System.IO;
using System.Globalization;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int passed = 0;
void Check(bool ok, string name)
{
    if (!ok) throw new Exception(name);
    Console.WriteLine($"OK {++passed}  {name}");
}
void Reject(Action run, string message)
{
    try { run(); }
    catch (Exception e) when (e.Message.Contains(message)) { Check(true,message); return; }
    throw new Exception(message);
}
var source = Path.Combine(AppContext.BaseDirectory, "../../../../Materials/Расчёты.xlsx");
using var input = File.OpenRead(source);
var t = TransportWorkbook.Import(input, 0, null);
Check(t.Supply.SequenceEqual([350m,200m,300m]) && t.Demand.SequenceEqual([170m,140m,200m,195m,145m]),"Вариант 10");
var d = new decimal[,] {{22,14,16,28,30},{19,17,26,36,36},{37,30,31,39,41}};
Check(t.Tariffs.Cast<decimal?>().SequenceEqual(d.Cast<decimal>().Select(n=>(decimal?)n)), "Матрица");
decimal[] a = [350,200,300], b = [170,140,200,195,145];
var nw = TransportSolver.NorthwestCorner(d,a,b);
var low = TransportSolver.MinimumCost(d,a,b);
Check(nw.Cost==23930 && low.Cost==21740, "Опорные планы");
foreach (var plan in new[]{nw,low})
{
    Check(Enumerable.Range(0,3).All(i=>plan.Steps.Where(e=>e.Row==i).Sum(e=>e.Quantity)==a[i]), "Запасы");
    Check(Enumerable.Range(0,5).All(j=>plan.Steps.Where(e=>e.Column==j).Sum(e=>e.Quantity)==b[j]), "Спрос");
}
decimal[] u = [0,3,11], v = [16,14,16,28,30];
var opt = (decimal[,])low.Quantities.Clone();
opt[1,1]+=30; opt[1,3]-=30; opt[0,3]+=30; opt[0,1]-=30;
decimal cost = 0;
for(int i=0;i<3;i++)
    for(int j=0;j<5;j++)
    {
        if (opt[i,j]<0 || d[i,j]<u[i]+v[j]) throw new Exception("Недопустимый план");
        cost+=d[i,j]*opt[i,j];
    }
Check(cost==21590 && cost==a.Zip(u,(x,y)=>x*y).Sum()+b.Zip(v,(x,y)=>x*y).Sum(),"Двойственная оценка");
foreach(string ext in args.Contains("--xls") ? new[]{"xlsx","xlsm","xls"} : new[]{"xlsx","xlsm"})
{
    string file = Path.Combine(Path.GetTempPath(),Guid.NewGuid()+"."+ext);
    try
    {
        TransportWorkbook.Export(file,t,nw,low);
        TransportWorkbook.Export(file,t,nw,low);
        using var stream = File.OpenRead(file);
        Check(TransportWorkbook.SheetNames(stream).Count==2,"Добавление листа "+ext);
        stream.Position=0;
        var copy=TransportWorkbook.Import(stream,0,null);
        Check(copy.Tariffs.Cast<decimal?>().SequenceEqual(t.Tariffs.Cast<decimal?>()) &&
            copy.Supply.SequenceEqual(t.Supply) && copy.Demand.SequenceEqual(t.Demand),"Повторный импорт "+ext);
    }
    finally {File.Delete(file);}
}
t.Supply[0]=351;
Check(t.Balance().Demand[5]==1,"Фиктивный потребитель");
t.Supply[0]=349;
Check(t.Balance().Supply[3]==1,"Фиктивный поставщик");
Reject(()=>TransportSolver.MinimumCost(d,a,[1,2,3,4,5]),"должна совпадать");
Check(TransportSolver.MinimumCost(new decimal[,]{{1,1},{1,1}},[5,5],[5,5]).IsDegenerate,"Вырожденный план");
var lp=File.ReadAllText(Path.Combine(Path.GetDirectoryName(source)!,"Производство.txt"));
var result=SimplexSolver.Solve(lp.Split("---")[0].Split('\n',2)[1],3,5,false);
Check(result.Contains("147.64285714") && result.Contains("8.28571429") &&
    result.Contains("0.28571429") && result.Contains("13.78571429"),"Симплекс");
Check(SimplexSolver.Solve("1\n-1 <= -5\n1 >= 3",1,2,true).Contains("F = 5"),"Минимум");
Check(SimplexSolver.Solve("1\n1 = 7\n1 >= 3",1,2,true).Contains("F = 7"),"Равенство");
Reject(()=>SimplexSolver.Solve("1\n1 >= 5\n1 <= 3",1,2,false),"Нет допустимого решения");
Reject(()=>SimplexSolver.Solve("1\n1 >= 5",1,1,false),"не ограничена");
Reject(()=>SimplexSolver.Solve("1\n1 = a",1,1,false),"Проверьте число");
Console.WriteLine($"Пройдено проверок: {passed}");
