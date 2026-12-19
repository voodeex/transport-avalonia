using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

class Program
{
    [STAThread]
    static void Main()
    {
        new Application().Run(new Window {
            Title="Математическое моделирование • Вариант 10",
            Content=new PageView(), Width=990, Height=645, MinWidth=790, MinHeight=520,
            WindowStartupLocation=WindowStartupLocation.CenterScreen });
    }
}
class PageView : DockPanel
{
    TextBox input = Box(), answer = Box();
    ComboBox n = SizeList(3), m = SizeList(5);
    ComboBox mode = new() { MinWidth=100 };
    static ComboBox SizeList(int count) => new() {
        ItemsSource=Enumerable.Range(1,50), SelectedIndex=count-1, Width=55 };
    static TextBox Box() => new() {
        FontFamily=new FontFamily("Consolas"), FontSize=16, AcceptsReturn=true,
        Padding=new Thickness(12), BorderBrush=Brushes.LightSteelBlue,
        VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility=ScrollBarVisibility.Auto };
    void Top(UIElement item)
    {
        SetDock(item,Dock.Top);
        Children.Add(item);
    }
    void Example()
    {
        n.SelectedIndex=2;
        m.SelectedIndex=4;
        mode.SelectedIndex=0;
        input.Text = "6  5  7\n2  3  2  <=  60\n1  5  1  <=  80\n3  0  4  <=  80\n6  1  0  <=  50\n0  3  4  <=  56";
        answer.Clear();
    }
    void Run() => answer.Text = SimplexSolver.Solve(input.Text,n.SelectedIndex+1,m.SelectedIndex+1,mode.SelectedIndex==1);
    void Save(string path)
    {
        File.WriteAllText(path,$"LP {n.SelectedIndex+1} {m.SelectedIndex+1} "+
            $"{mode.SelectedIndex}\n{input.Text}\n---\n{answer.Text.Split("\nФайл сохранён:")[0]}");
        answer.AppendText("\nФайл сохранён: "+Path.GetFileName(path));
    }
    void LoadFile(string path)
    {
        var lines=File.ReadAllText(path).Replace("\r","").Split('\n');
        var h=lines[0].Split(' ');
        if (h.Length!=4 || h[0]!="LP" ||
            !int.TryParse(h[1],out int x) || x<1 || x>50 ||
            !int.TryParse(h[2],out int y) || y<1 || y>50 ||
            !int.TryParse(h[3],out int k) || k<0 || k>1)
            throw new Exception("Проверьте формат файла и выбранную вкладку.");
        n.SelectedIndex=x-1;
        m.SelectedIndex=y-1;
        mode.SelectedIndex=k;
        input.Text=string.Join("\n",lines.Skip(1).TakeWhile(s=>s!="---"));
        answer.Text="Загружен файл "+Path.GetFileName(path);
    }
    public PageView()
    {
        Margin=new Thickness(12);
        Top(new TextBlock { Text="Симплекс-метод",
            Foreground=Brushes.MidnightBlue,FontSize=25,FontWeight=FontWeights.Bold });
        Top(new TextBlock { Margin=new Thickness(0,8,0,14),TextWrapping=TextWrapping.Wrap,
            Text="Первая строка — коэффициенты цели. Ниже — ограничения со знаками <=, >= или =. Все x ≥ 0." });
        var bar=new WrapPanel();
        Top(bar);
        {
            bar.Children.Add(new TextBlock {Text="Переменных  "});
            bar.Children.Add(n);
            bar.Children.Add(new TextBlock {Text="   Ограничений  "});
            bar.Children.Add(m);
        }
        mode.ItemsSource=new[]{"Максимум","Минимум"};
        bar.Children.Add(mode);
        void ButtonFor(string title,Action action)
        {
            var button=new Button { Content=title, Padding=new Thickness(9,4,9,4),
                Margin=new Thickness(6,0,0,0), Background=Brushes.AliceBlue };
            button.Click+=(_,_)=>{
                try { action(); } catch(Exception e) { answer.Text=e.Message; }
            };
            bar.Children.Add(button);
        }
        ButtonFor("Решить",Run);
        ButtonFor("Вариант 10",Example);
        ButtonFor("Очистить",()=>{input.Clear(); answer.Clear();});
        ButtonFor("Сохранить",()=>{
            var d=new SaveFileDialog { Filter="Текст|*.txt" };
            if (d.ShowDialog()==true) Save(d.FileName);
        });
        ButtonFor("Загрузить",()=>{
            var d=new OpenFileDialog { Filter="Текст|*.txt" };
            if (d.ShowDialog()==true) LoadFile(d.FileName);
        });
        var grid=new Grid {Margin=new Thickness(0,16,0,0)};
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(0.8,GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(answer,1);
        answer.IsReadOnly=true;
        answer.Background=Brushes.AliceBlue;
        answer.Foreground=Brushes.DarkSlateGray;
        input.Margin=new Thickness(0,0,10,0);
        grid.Children.Add(input);
        grid.Children.Add(answer);
        Children.Add(grid);
        input.TextChanged+=(_,_)=>answer.Clear();
        foreach(var box in new[]{mode,n,m}) box.SelectionChanged+=(_,_)=>answer.Clear();
        Example();
    }
}
