using System.Globalization;
using System.Text;

public static class SimplexSolver
{
    static double Number(string s)
    {
        if (!double.TryParse(s.Replace(',', '.'), NumberStyles.Float,
            CultureInfo.InvariantCulture, out double v) || !double.IsFinite(v))
            throw new Exception($"Проверьте число «{s}».");
        return v;
    }
    static string[][] Read(string text, int rows)
    {
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries |
            StringSplitOptions.TrimEntries);
        if (lines.Length != rows)
            throw new Exception($"Ожидается строк: {rows}. Введено: {lines.Length}.");
        return lines.Select(l => l.Split((char[])null,
            StringSplitOptions.RemoveEmptyEntries)).ToArray();
    }
    public static string Solve(string text, int n, int m, bool min)
    {
        var lines = Read(text, m+1);
        if (lines[0].Length != n)
            throw new Exception($"В целевой функции должно быть {n} коэффициентов.");
        var c = lines[0].Select(Number).ToArray();
        const double eps = 1e-9;
        int end = n+m, rhs = end+m;
        var t = new double[m+1,rhs+1];
        var basis = new int[m];
        var log = new StringBuilder();
        for (int i=0; i<m; i++)
        {
            var r = lines[i+1];
            if (r.Length != n+2)
                throw new Exception($"Ограничение {i+1}: проверьте число элементов.");
            double b = Number(r[n+1]), sign = b<0 ? -1 : 1;
            for (int j=0; j<n; j++) t[i,j] = Number(r[j])*sign;
            t[i,n+i] = sign * (r[n] switch {
                "<=" or "≤" => 1, ">=" or "≥" => -1, "=" => 0,
                _ => throw new Exception("Допустимые знаки: <=, >=, =.") });
            t[i,rhs] = Math.Abs(b);
            basis[i] = t[i,n+i]==1 ? n+i : end+i;
            t[i,basis[i]] = 1;
        }
        void Subtract(int row, int pivot, double factor)
        {
            for (int j=0; j<=rhs; j++) t[row,j] -= factor*t[pivot,j];
        }
        // Приводим ведущий столбец к единичному методом Жордана — Гаусса.
        void Pivot(int row, int col)
        {
            double p = t[row,col];
            for (int j=0; j<=rhs; j++) t[row,j] /= p;
            for (int i=0; i<=m; i++)
                if (i!=row) Subtract(i,row,t[i,col]);
            basis[row] = col;
        }
        // Первая фаза устраняет искусственные переменные, вторая оптимизирует исходную цель.
        void Optimize(bool phaseOne)
        {
            for (int j=0; j<=rhs; j++)
                t[m,j] = phaseOne ? (j>=end && j<rhs ? 1 : 0)
                    : (j<n ? (min ? c[j] : -c[j]) : 0);
            for (int i=0; i<m; i++) Subtract(m,i,t[m,basis[i]]);
            for (int step=1; step<=10000; step++)
            {
                int col=0, row=-1;
                while (col<end && t[m,col]>=-eps) col++;
                if (col==end) return;
                double best = double.PositiveInfinity;
                for (int i=0; i<m; i++)
                {
                    if (t[i,col]<=eps) continue;
                    double ratio = t[i,rhs]/t[i,col];
                    if (ratio<best-eps || (Math.Abs(ratio-best)<=eps &&
                        row>=0 && basis[i]<basis[row]))
                    {
                        row=i;
                        best=ratio;
                    }
                }
                if (row<0) throw new Exception("Целевая функция не ограничена.");
                int old = basis[row];
                Pivot(row,col);
                double value = t[m,rhs]*(min && !phaseOne ? -1 : 1);
                log.AppendLine($"{(phaseOne?"I":"II")}.{step}  x{col+1} вместо x{old+1}   F = {value:0.######}");
            }
            throw new Exception("Превышено число итераций.");
        }
        if (basis.Any(k => k>=end))
        {
            Optimize(true);
            if (t[m,rhs]<-eps) throw new Exception("Нет допустимого решения.");
            for (int i=0; i<m; i++)
                if (basis[i]>=end)
                    for (int j=0; j<end; j++)
                        if (Math.Abs(t[i,j])>eps) { Pivot(i,j); break; }
        }
        Optimize(false);
        var x = new double[n];
        for (int i=0; i<m; i++)
            if (basis[i]<n) x[basis[i]] = t[i,rhs];
        double f = x.Zip(c,(v,w)=>v*w).Sum();
        if (!double.IsFinite(f) || x.Any(v => !double.IsFinite(v) || v < -eps))
            throw new ArithmeticException("Проверьте масштаб коэффициентов.");
        var output = new StringBuilder($"Оптимум F = {f:0.########}\n\n");
        for (int j=0; j<n; j++) output.AppendLine($"x{j+1} = {x[j]:0.########}");
        output.AppendLine("\nЗапасы по ограничениям");
        for (int i=0; i<m; i++)
        {
            var r = lines[i+1];
            double used = x.Zip(r,(v,s)=>v*Number(s)).Sum();
            output.AppendLine($"{i+1}   {used,10:0.####}  {r[n]}  {r[n+1],6}    остаток {Math.Abs(Number(r[n+1])-used):0.####}");
        }
        return output + "\nСмена базиса\n" + log;
    }
}
