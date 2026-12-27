using System.Text.RegularExpressions;

namespace Factory
{
    /// <summary>A versão de um desenho. Vai no fim do nome, como em «cubo v2», por isso aparece em todo o lado onde aparece o nome. Sem nada, é a 1.</summary>
    public static class Edition
    {
        public const int Last = 999;
        static readonly Regex tail = new Regex(@"^(.*\S)\s+[vV](\d{1,3})$");

        /// <summary>O nome sem a versão, e a versão, ou 0 se não a tiver escrita.</summary>
        public static (string name, int number) Split(string full)
        {
            var m = tail.Match((full ?? "").TrimEnd());
            return m.Success && int.Parse(m.Groups[2].Value) is int n && n > 0 ? (m.Groups[1].Value, n) : (full ?? "", 0);
        }

        public static string Join(string name, int number) => number > 1 ? $"{name.TrimEnd()} v{number}" : name;
    }
}
