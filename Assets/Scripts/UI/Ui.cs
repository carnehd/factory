using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Atalhos para criar interface por código.</summary>
    public static class Ui
    {
        static readonly CultureInfo pt = CultureInfo.GetCultureInfo("pt-PT");
        static FontAsset font, narrow;

        public static VisualElement Box(params string[] classes)
        {
            var e = new VisualElement();
            foreach (var c in classes) e.AddToClassList(c);
            // Só os painéis e as pegas apanham o rato; o resto deixa passar para o jogo.
            if (Array.IndexOf(classes, "panel") < 0 && Array.IndexOf(classes, "handle") < 0 && Array.IndexOf(classes, "step") < 0 && Array.IndexOf(classes, "ws-point") < 0) e.pickingMode = PickingMode.Ignore;
            return e;
        }

        public static Label Text(string text, params string[] classes)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            foreach (var c in classes) l.AddToClassList(c);
            return l;
        }

        public static Button Button(string text, Action onClick, params string[] classes)
        {
            var b = new Button(onClick) { text = text, focusable = false };
            foreach (var c in classes) b.AddToClassList(c);
            return b;
        }

        /// <summary>Botão com um ícone e, se houver, o nome ao lado ou por baixo (classe "big").</summary>
        public static Button IconButton(string icon, string text, Action onClick, float size, params string[] classes)
        {
            var b = Button("", onClick, classes);
            b.AddToClassList("with-icon");
            b.Add(new Icon(icon, size));
            if (!string.IsNullOrEmpty(text)) b.Add(Text(text, "icon-name"));
            return b;
        }

        /// <summary>Etiqueta de estado: "ok", "hm" (à espera) ou "no" (problema).</summary>
        public static VisualElement Chip(string kind, string icon, string text)
        {
            var c = Box("chip", kind);
            c.Add(new Icon(icon, 13));
            c.Add(Text(text));
            return c;
        }

        /// <summary>Linha "nome ... valor" dos cartões de pormenores.</summary>
        public static VisualElement Fact(string name, string value)
        {
            var r = Box("row", "between", "fact");
            r.Add(Text(name, "muted"));
            r.Add(Text(value, "value"));
            return r;
        }

        /// <summary>Progresso em segmentos, um por peça. Com muitas peças passa a uma barra seguida.</summary>
        public static VisualElement Segments(int done, int total)
        {
            if (total > 14) return Bar(done / (float)total);
            var r = Box("row", "segments");
            for (int i = 0; i < total; i++)
            {
                var s = Box("seg");
                s.EnableInClassList("done", i < done);
                r.Add(s);
            }
            return r;
        }

        public static VisualElement Bar(float share)
        {
            var t = Box("track");
            var f = Box("fill");
            f.style.width = Length.Percent(100 * Mathf.Clamp01(share));
            t.Add(f);
            return t;
        }

        public static string Euro(int v) => v.ToString("N0", pt) + " €";
        /// <summary>Litros, com uma casa abaixo de 10. O que ainda tem tinta nunca se mostra como 0.</summary>
        public static string Litres(float v) => (v <= 0 ? "0" : v < 9.95f ? Mathf.Max(0.1f, v).ToString("0.#", pt) : v.ToString("0", pt)) + " L";

        /// <summary>Letra do sistema, com meio-negrito e negrito a sério. Sem ela fica a do Unity.</summary>
        public static void UseFont(VisualElement root)
        {
            if (!font)
            {
                try
                {
                    font = FontAsset.CreateFontAsset("Segoe UI", "Semibold", 64);
                    var bold = FontAsset.CreateFontAsset("Segoe UI", "Bold", 64);
                    if (font && bold)
                    {
                        var w = font.fontWeightTable;
                        w[7].regularTypeface = bold;
                    }
                }
                catch (Exception e) { Debug.LogWarning("Sem a letra do sistema: " + e.Message); }
            }
            if (font) root.style.unityFontDefinition = FontDefinition.FromSDFFont(font);
        }

        /// <summary>Letra estreita e forte dos cartões e do cimo do ecrã de jogo: a do Windows mais parecida com a do desenho. Sem ela fica a de sempre.</summary>
        public static T Narrow<T>(T e) where T : VisualElement
        {
            if (!narrow)
            {
                try
                {
                    // A letra é um só ficheiro com quinze formas: a 14.ª é a estreita meio-negrita.
                    string file = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "bahnschrift.ttf");
                    if (System.IO.File.Exists(file)) narrow = Shape(file, 14);
                    // A 15.ª é a mesma em negrito.
                    if (narrow && Shape(file, 15) is FontAsset thick && thick) narrow.fontWeightTable[7].regularTypeface = thick;
                }
                catch (Exception x) { Debug.LogWarning("Sem a letra estreita: " + x.Message); }
            }
            if (narrow) e.style.unityFontDefinition = FontDefinition.FromSDFFont(narrow);
            return e;
        }

        static FontAsset Shape(string file, int nr)
        {
            var f = FontAsset.CreateFontAsset(file, nr << 16, 64, 7, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024);
            if (!f) return null;
            // As letras desenham-se já todas: depois o Unity não volta a achar esta forma. Faltando alguma, fica a letra de sempre.
            var all = new System.Text.StringBuilder();
            for (char c = ' '; c <= 'ÿ'; c++) if (!char.IsControl(c) && c != '\u00AD') all.Append(c);
            all.Append("€–—…“”‘’•×−→←↑↓≈\u202F");
            f.TryAddCharacters(all.ToString(), out string missing);
            Debug.Log($"[Letra] estreita {nr}: {f.characterTable.Count} letras, faltam \"{missing}\"");
            f.atlasPopulationMode = AtlasPopulationMode.DynamicOS;
            return f.characterTable.Count < 180 ? null : f;
        }
    }

    /// <summary>Ícone de um só traço, com a cor do texto à volta. Os furos têm a cor do fundo onde está pousado.</summary>
    public sealed class Icon : VisualElement
    {
        // Partes separadas por |. Antes de : o modo: f cheio, h furo, s traço e t traço da cor do fundo, com a grossura. Quadro de 24 x 24.
        static readonly Dictionary<string, string> art = new Dictionary<string, string>
        {
            ["coin"] = "f:M2.5 12a9.5 9.5 0 1 0 19 0a9.5 9.5 0 1 0 -19 0z|t1.8:M15.5 8.2a4.6 4.6 0 1 0 0 7.6M7 10.8h6M7 13.2h6",
            ["play"] = "f:M6 4v16l13-8z",
            ["fast"] = "f:M3 5v14l9-7zM12 5v14l9-7z",
            ["pause"] = "f:M6 4h4v16H6zM14 4h4v16h-4z",
            ["gear"] = "f:M10 2h4l.6 2.9 2 .9 2.5-1.6 2.8 2.8-1.6 2.5.8 2 2.9.5v4l-2.9.6-.8 2 1.6 2.4-2.8 2.8-2.5-1.6-2 .9L14 24h-4l-.6-2.9-2-.8-2.5 1.6-2.8-2.8 1.6-2.5-.8-2L0 14v-4l2.9-.6.8-2L2.1 5l2.8-2.8 2.5 1.6 2-.9z|h:M8.2 13a3.8 3.8 0 1 0 7.6 0a3.8 3.8 0 1 0 -7.6 0z",
            ["folder"] = "f:M2 5.5A1.5 1.5 0 0 1 3.5 4H9l2.5 3H20a1.5 1.5 0 0 1 1.5 1.5V10H6.5L3.8 18H2zM7.6 11.6H23L20.2 20H4.8z",
            ["people"] = "f:M4.8 8a4.2 4.2 0 1 0 8.4 0a4.2 4.2 0 1 0 -8.4 0zM1.5 21c0-5 3-7.5 7.5-7.5s7.5 2.5 7.5 7.5zM14.6 4.1a4.2 4.2 0 0 1 0 7.8a6 6 0 0 0 0-7.8zM18.4 21c0-3.300-1-5.700-2.800-7.300c4 .2 6.900 2.700 6.900 7.300z",
            ["more"] = "f:M2 12a2.6 2.6 0 1 0 5.2 0a2.6 2.6 0 1 0 -5.2 0zM9.4 12a2.6 2.6 0 1 0 5.2 0a2.6 2.6 0 1 0 -5.2 0zM16.8 12a2.6 2.6 0 1 0 5.2 0a2.6 2.6 0 1 0 -5.2 0z",
            ["trash"] = "f:M5 7h14l-1.3 14H6.3zM9 3h6l1 2h4v1.8H4V5h4z",
            ["pen"] = "f:M4 16 15 5l4 4L8 20l-5 1zM16 4l2-2 4 4-2 2z",
            ["truck"] = "f:M1 6h13v10H1zM15 9h4l4 4v3h-8zM3.4 18a2.6 2.6 0 1 0 5.2 0a2.6 2.6 0 1 0 -5.2 0zM15.4 18a2.6 2.6 0 1 0 5.2 0a2.6 2.6 0 1 0 -5.2 0z",
            ["up"] = "f:M12 3l9 10h-5v8H8v-8H3z",
            ["list"] = "f:M4 3h5a3 3 0 0 1 6 0h5v19H4z|t1.8:M7 9h10M7 13h10M7 17h6",
            ["arm"] = "f:M3 18h13v4H3zM6.2 10a2.8 2.8 0 1 0 5.6 0a2.8 2.8 0 1 0 -5.6 0zM12.2 5a2.8 2.8 0 1 0 5.6 0a2.8 2.8 0 1 0 -5.6 0z|s3.2:M9 18V10l6-5 5 6v3",
            ["bolt"] = "f:M14 1.5 4 13.5h6.5L9 22.5 20 10h-6.8z",
            // Dois mordentes a apertar uma peça.
            ["clamp"] = "f:M9 8H15V16H9zM2 5H7V19H2zM17 5H22V19H17z",
            ["drop"] = "f:M12 1.5C12 1.5 4.5 10 4.5 15A7.5 7.5 0 0 0 19.5 15C19.5 10 12 1.5 12 1.5z",
            ["stroll"] = "f:M10.8 4.500a2.200 2.200 0 1 0 4.400 0a2.200 2.200 0 1 0 -4.400 0z|s2.400:M12.500 9l-4 2.500-1 4M12.500 9l-1 6 4 3 1 4.500M11.500 15l-2 4-3 3M12.500 9l2.500 4 3.500 1",
            ["help"] = "s2.400:M2.500 12a9.500 9.500 0 1 0 19 0a9.500 9.500 0 1 0 -19 0M9 9.500a3 3 0 1 1 4.500 2.600c-1 .6-1.500 1.200-1.500 2.400|f:M10.500 17.300a1.500 1.500 0 1 0 3 0a1.500 1.500 0 1 0 -3 0z",
            ["leave"] = "s2.600:M14 3.500H4.500v17H14M9.500 12h12M17.500 7.500L22 12l-4.500 4.500",
            ["home"] = "f:M12 2 1.5 11.5H4.5V21.5H19.5V11.5H22.5z|h:M9.5 21.5V14H14.5V21.5z",
            ["bars"] = "f:M2 13h5.5v8H2zM9.3 8h5.5v13H9.3zM16.5 3H22v18h-5.5z",
            ["plus"] = "f:M10 3h4v7h7v4h-7v7h-4v-7H3v-4h7z",
            ["minus"] = "f:M3 10h18v4H3z",
            ["x"] = "f:M5 2l7 7 7-7 3 3-7 7 7 7-3 3-7-7-7 7-3-3 7-7-7-7z",
            ["wrench"] = "f:M21.5 7a6 6 0 0 1-8.2 5.8L6.5 20.5l-3.3-3.2 7.5-7A6 6 0 0 1 17.3 2.3L14 5.8l1 3.2 3.2 1z",
            ["move"] = "f:M12 1l4 4h-2.5v5.5H19V8l4 4-4 4v-2.5h-5.5V19H16l-4 4-4-4h2.5v-5.5H5V16l-4-4 4-4v2.5h5.5V5H8z",
            ["fork"] = "f:M3 9h2V5.5A1.5 1.5 0 0 1 6.5 4H11l3 6v6H3zM15.5 2h1.8v14H15.5zM17.3 14.4H23v1.7h-5.7zM3.4 18.6a2.2 2.2 0 1 0 4.4 0a2.2 2.2 0 1 0 -4.4 0zM10.6 18.6a2.2 2.2 0 1 0 4.4 0a2.2 2.2 0 1 0 -4.4 0z|h:M7 6h3l2 4H7z",
            ["stripes"] = "s2.6:M2 13L22 5|s2.6:M2 20l5 -2|s2.6:M10 16.8l5 -2|s2.6:M18 13.6l4 -1.6",
            ["three"] = "s3:M7 4h10l-6 6.5c4 0 6.5 1.6 6.5 4.8 0 3 -2.4 4.9 -5.6 4.9 -2.3 0 -4.2 -0.9 -5.2 -2.6",
            ["post"] = "f:M3 3h18v8H3zM11 11h2v9h-2zM7.5 19.6h9V22h-9z",
            ["eye"] = "f:M12 4c6 0 10 6 11 8-1 2-5 8-11 8S2 14 1 12c1-2 5-8 11-8z|h:M8 12a4 4 0 1 0 8 0a4 4 0 1 0 -8 0z",
            ["check"] = "f:M3 12l3-3 4 4 8-9 3 3-11 12z",
            ["saw"] = "f:M12 1l2.3 3.5L18 3l.5 4 4 .8-1.6 3.7L23 14l-3.5 2 .3 4.2-4.1-.7L12 23l-2.7-3.5-4.1.7.3-4.2L2 14l2.1-2.5L2.5 7.8l4-.8L7 3l3.7 1.5z|h:M8.6 12a3.5 3.5 0 1 0 7 0a3.5 3.5 0 1 0 -7 0z",
            ["drill"] = "f:M8 1h8v6H8zM9 8.5h6l-1 2.5 1 2-1.5 2.5.5 2L12 23l-2-5.5.5-2L9 13l1-2z",
            ["holesaw"] = "f:M10.4 1h3.2v5h-3.2zM4 6h16v12l-2.7 4-2.6-4-2.7 4-2.7-4-2.6 4L4 18z|h:M7.2 10h2.4v5H7.2zM14.4 10h2.4v5h-2.4z",
            ["press"] = "f:M4 2h16v4H4zM10 6h4v5h4v4H6v-4h4zM3 18h18v4H3z",
            ["stretch"] = "s2.6:M4 20L20 4M12.5 4H20v7.5M11.5 20H4v-7.5",
            ["rot"] = "s3.2:M19 13a7.2 7.2 0 1 1-2.5-6|f:M21 2v8h-8z",
            ["paint"] = "f:M12 1.5s7.5 8 7.5 13.3a7.5 7.5 0 0 1-15 0C4.5 9.5 12 1.5 12 1.5z",
            ["lathe"] = "f:M12 1l8 17a8 3.8 0 0 1-16 0z",
            ["mould"] = "f:M13 1s1 4 4 7 3 5 3 7a8 8 0 0 1-16 0c0-3 2-5 3-7 1 2 2 3 3 3 1-3 0-6 3-10z",
            ["claw"] = "f:M10 2h4v4h5v5h2v10h-5v-3h2v-7H6v7h2v3H3V11h2V6h5z",
            ["cups"] = "f:M10 2h4v5h7v4h-3v4H16v-4H8v4H6v-4H3V7h7zM3 17h8v4H3zM13 17h8v4h-8z",
            ["magnet"] = "f:M10 2h4v4h5v8H5V6h5zM5 16h14v5H5z",
            ["soft"] = "f:M9 2h6v5H9zM4 7h16v3H4z|s2.6:M6 10c-3 4-3 8 2 12M18 10c3 4 3 8-2 12",
            ["rivet"] = "f:M4 5a8 5 0 0 1 16 0v2H4zM9.500 7h5v8h-5zM3 15h18v2.500H3zM3 18.500h18V21H3z",
            ["screw"] = "f:M6 2h12v4H6zM10 6h4v12l-2 4.500-2-4.500z|s2:M7.500 10.500l9-2M7.500 14l9-2M8.500 17.500l7-2",
            ["join"] = "f:M2 9h9v12H2zM13 9h9v12h-9zM7 3h10v4H7z",
            ["box"] = "f:M2 6 12 1l10 5v12l-10 5-10-5z|t1.6:M2 6l10 5 10-5M12 11v12",
            ["warn"] = "f:M12 2 23 21H1z|h:M11 9h2v6h-2zM11 16.5h2v2h-2z",
            ["info"] = "f:M2 12a10 10 0 1 0 20 0a10 10 0 1 0 -20 0z|t2.800:M12 11v6.200M12 6.700v.400",
            ["copy"] = "f:M2 2h13v4H6v11H2zM8 8h14v14H8z",
            ["paste"] = "f:M4 4h4V2h8v2h4v18H4z|h:M9 5h6v2H9zM7 10h10v2H7zM7 14h10v2H7z",
            ["turn"] = "s3:M5 11a7.2 7.2 0 1 0 2.5-6|f:M3 2v8h8z",
            ["back"] = "f:M11 3v6h11v6H11v6L1 12z",
            ["bridge"] = "s3:M1 17h4l5-9h4l5 9h4|f:M9.4 17.5a2.6 2.6 0 1 0 5.2 0a2.6 2.6 0 1 0 -5.2 0z",
            ["belt"] = "s2.4:M5.5 10.5h13a4 4 0 0 1 0 8h-13a4 4 0 0 1 0-8z|f:M4.2 14.5a1.5 1.5 0 1 0 3 0a1.5 1.5 0 1 0 -3 0zM10.5 14.5a1.5 1.5 0 1 0 3 0a1.5 1.5 0 1 0 -3 0zM16.8 14.5a1.5 1.5 0 1 0 3 0a1.5 1.5 0 1 0 -3 0zM8 2.5h8v6H8z",
            ["corner"] = "s3.4:M5 22V12a7 7 0 0 1 7-7h4|f:M15 0l8 5-8 5z",
            ["lift"] = "f:M2 2h3v20H2zM19 2h3v20h-3zM6 17h12v3H6zM12 3l5 6h-3.4v5h-3.2V9H7z",
            ["shelf"] = "f:M2 2h2.6v20H2zM19.4 2H22v20h-2.6zM4 9.6h16V12H4zM4 18.6h16V21H4zM6 4h5v5H6zM12.6 5.5H18V9h-5.4zM6 13.4h6.4V18H6zM14 12.8h4V18h-4z",
            ["floor"] = "f:M2 2h9v9H2zM13 2h9v9h-9zM2 13h9v9H2z|s2.2:M14.1 14.1h6.8v6.8h-6.8z",
            ["factory"] = "f:M2 22V10l6 4v-4l6 4V2h5l3 20z|h:M5 16.5h3.4v2.4H5zM11 16.5h3.4v2.4H11z",
            ["wheel"] = "s2.6:M2.5 12a9.5 9.5 0 1 0 19 0a9.5 9.5 0 1 0 -19 0z|s2.4:M3 10.5l7 1.2M21 10.5l-7 1.2M12 13v8|f:M9.2 12a2.8 2.8 0 1 0 5.6 0a2.8 2.8 0 1 0 -5.6 0z",
            ["route"] = "f:M2 19a3 3 0 1 0 6 0a3 3 0 1 0 -6 0zM16 5a3 3 0 1 0 6 0a3 3 0 1 0 -6 0z|s2.6:M8 19h6a3.5 3.5 0 0 0 0-7h-4a3.5 3.5 0 0 1 0-7h6",
            ["power"] = "s3:M7 6a8 8 0 1 0 10 0M12 2v9",
            ["flag"] = "f:M4 2h2.6v20H4zM7.4 3H21l-3.6 4.6L21 12H7.4z",
            ["line"] = "s3:M2 17h6V7h8v10h6",
            ["gauge"] = "s2.8:M4.5 18a9 9 0 1 1 15 0|s2.6:M12 13l5-5",
            ["ruler"] = "f:M1 7h22v10H1z|t1.6:M5 7v5M9 7v3.5M13 7v5M17 7v3.5M20.5 7v3.5",
            ["min"] = "s2.4:M2 14h20|f:M5 3h14v8H5zM12 24l-4.5-6h9z",
            ["recy"] = "s3:M12 3l6 10M20 17H7M4.500 15 10 5|f:M20.500 8.500V16l-6-3.500zM9 12.500v9L2.500 17zM6 7l7-5 .5 7.500z",
            ["sound"] = "f:M2 8.500h5L13 3.500v17L7 15.500H2z|s2.200:M16 8.500a5 5 0 0 1 0 7M18.500 5.500a9 9 0 0 1 0 13",
            ["screen"] = "s2.400:M2.500 4h19v12.500h-19zM12 16.500v4M7 21h10",
            ["keys"] = "s2.200:M1.500 5.500h21v13h-21z|s2.200:M5 9.500h1.500M9 9.500h1.500M13 9.500h1.500M17 9.500h1.500M7 14.500h10",
            ["sliders"] = "s2.200:M5 2.500v7M5 15v6.500M12 2.500v4M12 12v9.500M19 2.500v10M19 18v3.500M2 12.200h6M9 9.200h6M16 15.200h6",
            ["leaf"] = "f:M12 13C12 7 7.500 3.500 2 3.500C2 9.500 6 13 12 13zM12.500 11C12.500 7 16 4.500 22 4.500C22 9.500 18 12.500 12.500 11z|s2.400:M12.200 11v10.500",
            ["flame"] = "f:M12.500 1.500C13.500 6.500 19 9 19 15.200A7 7 0 0 1 5 15.200C5 12 6.500 10 8 8.500C8.300 10.500 9.200 11.500 10.300 12C10 8 10.500 4.500 12.500 1.500z",
            ["endless"] = "s2.600:M12 12C9.500 8.500 8 7.500 6.200 7.500a4.500 4.500 0 0 0 0 9C8 16.500 9.500 15.500 12 12C14.500 8.500 16 7.500 17.800 7.500a4.500 4.500 0 0 1 0 9C16 16.500 14.500 15.500 12 12z",
            ["lock"] = "f:M4 10h16v12H4z|s2.600:M7.500 11V7a4.500 4.500 0 0 1 9 0v4",
            ["chev"] = "s4:M4 17l8-9 8 9",
            ["left"] = "s3:M15 5L8 12L15 19",
            ["right"] = "s3:M9 5L16 12L9 19",
            ["zoom"] = "s2.6:M3.5 10a6.5 6.5 0 1 0 13 0a6.5 6.5 0 1 0 -13 0zM15 15l6.5 6.5|s2:M10 7v6M7 10h6",
            ["star"] = "f:M12 2.2l3 6.3 6.9 .9-5.05 4.8 1.25 6.85L12 17.7l-6.1 3.35 1.25-6.85L2.1 9.4l6.9-.9z|s2:M12 2.2l3 6.3 6.9 .9-5.05 4.8 1.25 6.85L12 17.7l-6.1 3.35 1.25-6.85L2.1 9.4l6.9-.9z",
            ["starO"] = "s2:M12 2.2l3 6.3 6.9 .9-5.05 4.8 1.25 6.85L12 17.7l-6.1 3.35 1.25-6.85L2.1 9.4l6.9-.9z",
            ["find"] = "s2.6:M3.5 10a6.5 6.5 0 1 0 13 0a6.5 6.5 0 1 0 -13 0zM15 15l6.5 6.5",
            ["save"] = "s2.4:M3 3h14l4 4v14H3z|f:M7 3h8v6H7zM6 13h12v8H6z",
            ["undo"] = "s3:M8 5.5h7a6 6 0 0 1 0 12H6|f:M9 0v11L1.5 5.5z",
            ["reset"] = "s2.6:M5.2 7.5A8.6 8.6 0 1 1 3.6 13|f:M3 1.5v8.5h8.5z|f:M12 9.6a2.6 2.6 0 1 0 .01 0z",
            ["redo"] = "s3:M16 5.5H9a6 6 0 0 0 0 12h9|f:M15 0v11l7.5-5.5z",
            ["cutH"] = "s2.2:M4 4h16v16H4z|s3:M0 12h24",
            ["cutV"] = "s2.2:M4 4h16v16H4z|s3:M12 0v24",
            ["cutD"] = "s2.2:M4 4h16v16H4z|s3:M1 1l22 22",
            ["blade"] = "s3:M3 20C6 8 10 20 13 11S18 4 21 4",
            ["swap"] = "f:M1 7.5 7 2v3.6h14v3.8H7V13zM23 16.5 17 22v-3.6H3v-3.8h14V11z",
            ["out1"] = "f:M2 3h12v18H2zM15 9.8h3V6.5l6 5.5-6 5.5v-3.3h-3z|h:M6.6 7h3v10h-3z",
            ["out2"] = "f:M2 3h12v18H2zM15 9.8h3V6.5l6 5.5-6 5.5v-3.3h-3z|h:M4.6 7h2.5v10H4.6zM8.9 7h2.5v10H8.9z",
            ["holeT"] = "f:M3 8h18v14H3z|h:M9.5 8h5v14h-5z|f:M10.5 0h3v4h2.5L12 7.6 8 4h2.5z",
            ["holeS"] = "f:M8 3h14v18H8z|h:M8 9.5h14v5H8z|f:M0 10.5h3V8l4 4-4 4v-2.5H0z",
            ["holeO"] = "f:M2 3h14v18H2z|h:M2 9.5h14v5H2z|f:M24 10.5h-3V8l-4 4 4 4v-2.5h3z",
            ["holeB"] = "s2.4:M4 4h16v16H4z|f:M9 12a3 3 0 1 0 6 0a3 3 0 1 0 -6 0z",
            ["holeF"] = "f:M3 3h18v18H3z|h:M8 12a4 4 0 1 0 8 0a4 4 0 1 0 -8 0z",
            ["axX"] = "s2.2:M1 12h22|f:M24 12l-5 4V8z|s2.6:M12 4c-5 0-5 16 0 16",
            ["axY"] = "s2.2:M12 1v22|f:M12 0l4 5H8z|s2.6:M4 12c0 5 16 5 16 0",
            ["axZ"] = "s2.2:M3 21 21 3|f:M23 1l-1.500 6.500-5-5z|s2.6:M6 7c-3 4 7 14 11 11",
            ["pAll"] = "f:M2 6 12 1l10 5v12l-10 5-10-5z|t1.4:M2 6l10 5 10-5M12 11v12",
            ["pTop"] = "f:M2 6 12 1l10 5-10 5z|s1.8:M3 8.500v9l9 4.500 9-4.500v-9",
            ["pSide"] = "f:M2 8l9 4.500V23l-9-4.500zM22 8l-9 4.500V23l9-4.500z|s1.8:M3.500 6 12 2l8.500 4-8.500 4z",
            ["ball"] = "f:M2.5 12a9.5 9.5 0 1 0 19 0a9.5 9.5 0 1 0 -19 0z",
            ["tube"] = "f:M5 5c0-4.5 14-4.5 14 0v14c0 4.5-14 4.5-14 0z|t1.6:M5 5.5c0 4 14 4 14 0",
            ["curve"] = "f:M7 2h10c1 4-3 5-3 9s6 5 4 11H6c-2-6 4-7 4-11S6 6 7 2z",
            ["cup"] = "f:M3 3h4.500v13.500h9V3H21v18H3z",
            ["full"] = "f:M4 3h16v18H4z",
            ["glue"] = "f:M9 1h6v4l3 4v13H6V9l3-4z|h:M9 13h6v5H9z",
            ["nail"] = "f:M6 2h12v3.500H6zM10.300 5.500h3.400V18L12 23l-1.700-5z",
            ["plug"] = "f:M1 5h9v14H1zM14 5h9v14h-9z|f:M10 10h4v4h-4z",
            ["onTop"] = "f:M6 2h12v8H6z|s2.2:M3.100 12.100h17.800v9.800H3.100z",
            ["onF"] = "f:M1 12h10v10H1z|s2.2:M12.100 4.100h9.800v17.800h-9.800z",
            ["onB"] = "f:M13 12h10v10H13z|s2.2:M2.100 4.100h9.800v17.800H2.100z",
            ["sand"] = "f:M3 4h18v7H3zM6 12h12v3H6z|s2:M3 19h3M9 21h3M15 19h3M20 22h1",
            ["pathLine"] = "s4:M3 12h18",
            ["pathRect"] = "s2.6:M3 5h18v14H3z",
            ["pathRound"] = "s2.6:M3 12a9 9 0 1 0 18 0a9 9 0 1 0 -18 0",
            ["pathEdge"] = "s2.6:M3 4h18v16H3z|f:M8.5 9h7v6h-7z",
            ["millSlot"] = "f:M2 4h20v16H2z|h:M5 7h14v10H5z|f:M8 10h8v4H8z",
            ["millBoss"] = "f:M1.5 14h6V5h9v9h6v6h-21z",
            ["millBox"] = "f:M2 4h20v16H2z|h:M5 7h14v10H5z",
            ["millCut"] = "s2:M1 3h22v18H1z|f:M6 7.5h12v9H6z",
            ["tipFlat"] = "f:M7 2h10v20H7z",
            ["tipBall"] = "f:M7 2h10v13.500c0 9-10 9-10 0z",
            ["deburr"] = "f:M2 13h11v8H2z|s2:M13 13l3-3M9 13l2-4M5 13V9|f:M17 2l5 5-3 3-5-5z",
            ["polish"] = "f:M9 8a6 6 0 1 0 .01 0z|h:M9 12a2 2 0 1 0 .01 0z|f:M18 1l1.500 3.500L23 6l-3.500 1.500L18 11l-1.500-3.500L13 6l3.500-1.500z",
            ["engrave"] = "f:M13 2h7v7l-7 6-3-3zM8.500 13.500l2 2-3.500 1.500z|s2:M3 21h18",
            ["tipV"] = "f:M5 2h14v8l-7 12-7-12z",
            ["tipRound"] = "f:M2 2h20v5c-6 0-9 5-9 15h-2C11 12 8 7 2 7z",
            ["contour"] = "s3.4:M3 3h18v18H3z|f:M9 9h6v6H9z",
            ["jet"] = "f:M8.500 1h7v5h-7zM10 7.500h4l-.8 4h-2.400zM2 17h7.500v3H2zM14.500 17H22v3h-7.500z|s1.800:M12 12.500v10M7.500 14.500l-2-2M16.500 14.500l2-2",
            ["sheet"] = "f:M2 4h20v16H2z|h:M5 7h6v6H5zM13.500 7h5.500v6h-5.500z",
            ["corebit"] = "f:M10.400 1h3.200v5h-3.200zM5 6h14v3H5zM5 10h3v11H5zM16 10h3v11h-3z|f:M10 17h4v5h-4z",
            ["mill"] = "f:M8 1h8v6H8zM8.500 8h7v13h-7z|t1.800:M8 13l8-4M8 17.500l8-4M8 22l8-4",
            ["bend"] = "s4:M2 19h12V3|s2:M18 19c2-1 4-4 4-8",
            ["coil"] = "s2.600:M3 5c0 4 18 4 18 0M3 11c0 4 18 4 18 0M3 17c0 4 18 4 18 0M21 5c0 4-18 2-18 6M21 11c0 4-18 2-18 6",
            ["roll"] = "s3:M4 14a8 8 0 1 1 14 4|s3:M1 21h15|f:M9.500 13a2.500 2.500 0 1 0 5 0a2.500 2.500 0 1 0 -5 0z",
            ["cold"] = "s2.400:M12 1v22M2.500 6.500l19 11M21.500 6.500l-19 11|s2:M9 3l3 3 3-3M9 21l3-3 3 3",
            ["time"] = "s2.400:M2.500 12a9.500 9.500 0 1 0 19 0a9.500 9.500 0 1 0 -19 0M12 6v6l4 3",
            ["plastic"] = "f:M12 1c3 5 6 8 6 12a6 6 0 0 1-12 0c0-4 3-7 6-12z|h:M9 14h6v3H9z",
            ["bigmould"] = "s2.200:M1.100 8.100h21.800v13.800H1.100z|f:M5 12h14v6H5zM9 2h6v5H9z",
            ["recycle"] = "s2.600:M7 8l5-6 5 6M17 14l-5 7-5-7|s2.600:M4 13a8 8 0 0 1 3-6M20 11a8 8 0 0 1-3 7",
            ["rail"] = "s2.400:M1 19h22M1 23h22|f:M7 13h10v5H7zM11 4h2v9h-2z|s2:M12 4l6-2",
            ["grid"] = "s2.200:M2 2h20v20H2zM2 12h20M12 2v20"
        };

        sealed class Part { public char mode; public float width; public List<(List<Vector2> points, bool closed)> lines; }
        static readonly Dictionary<string, List<Part>> parsed = new Dictionary<string, List<Part>>();

        readonly List<Part> parts;

        static List<Part> Parts(string name)
        {
            if (parsed.TryGetValue(name, out var parts)) return parts;
            parts = new List<Part>();
            foreach (var p in art[name].Split('|'))
            {
                int c = p.IndexOf(':');
                parts.Add(new Part { mode = p[0], width = c > 1 ? float.Parse(p.Substring(1, c - 1), CultureInfo.InvariantCulture) : 0, lines = SvgPath.Parse(p.Substring(c + 1)) });
            }
            return parsed[name] = parts;
        }

        /// <summary>As formas de um ícone, para o pintar noutro lado.</summary>
        public static List<(char mode, float width, List<(List<Vector2> points, bool closed)> lines)> Shapes(string name) => Parts(name).ConvertAll(p => (p.mode, p.width, p.lines));

        /// <summary>O nome do desenho.</summary>
        public readonly string kind;

        public Icon(string name, float size)
        {
            kind = name;
            pickingMode = PickingMode.Ignore;
            AddToClassList("icon");
            style.width = style.height = size;
            style.flexShrink = 0;
            parts = Parts(name);
            generateVisualContent += Draw;
            // Os furos são pintados com a cor do fundo: quando ela muda, o desenho tem de mudar também.
            schedule.Execute(() => { if (Behind() != drawnOn) MarkDirtyRepaint(); }).Every(60);
        }

        Color drawnOn;
        /// <summary>A cor por trás, quando é desenhada e não a do fundo do elemento.</summary>
        public Color? over;

        Color Behind()
        {
            if (over is Color o) return o;
            for (VisualElement e = parent; e != null; e = e.parent) if (e.resolvedStyle.backgroundColor is { a: > 0.3f } c) return new Color(c.r, c.g, c.b);
            return Color.white;
        }

        void Draw(MeshGenerationContext c)
        {
            var g = c.painter2D;
            float k = contentRect.width / 24;
            Color ink = resolvedStyle.color, hole = drawnOn = Behind();
            g.lineJoin = LineJoin.Round;
            foreach (var p in parts)
            {
                bool fill = p.mode == 'f' || p.mode == 'h';
                g.BeginPath();
                foreach (var (points, closed) in p.lines)
                {
                    for (int i = 0; i < points.Count; i++) if (i == 0) g.MoveTo(points[i] * k); else g.LineTo(points[i] * k);
                    if (closed) g.ClosePath();
                }
                if (fill) { g.fillColor = p.mode == 'f' ? ink : hole; g.Fill(FillRule.NonZero); }
                else { g.strokeColor = p.mode == 's' ? ink : hole; g.lineWidth = p.width * k; g.Stroke(); }
            }
        }
    }

    /// <summary>Lê caminhos SVG e devolve-os em linhas de pontos.</summary>
    static class SvgPath
    {
        public static List<(List<Vector2>, bool)> Parse(string d)
        {
            var all = new List<(List<Vector2>, bool)>();
            List<Vector2> now = null;
            Vector2 at = default, start = default, ctrl = default;
            int i = 0;
            char cmd = 'M';
            bool curved = false;
            float Num()
            {
                while (i < d.Length && (d[i] == ' ' || d[i] == ',')) i++;
                int from = i;
                bool dot = false;
                if (d[i] == '-' || d[i] == '+') i++;
                while (i < d.Length && (char.IsDigit(d[i]) || (d[i] == '.' && !dot))) { dot |= d[i] == '.'; i++; }
                return float.Parse(d.Substring(from, i - from), CultureInfo.InvariantCulture);
            }
            void To(Vector2 p) { if (now == null) { now = new List<Vector2> { at }; all.Add((now, false)); } now.Add(p); at = p; }
            while (true)
            {
                while (i < d.Length && (d[i] == ' ' || d[i] == ',')) i++;
                if (i >= d.Length) break;
                if (char.IsLetter(d[i])) cmd = d[i++];
                bool rel = char.IsLower(cmd);
                Vector2 o = rel ? at : default;
                switch (char.ToUpper(cmd))
                {
                    case 'M':
                        at = start = o + new Vector2(Num(), Num());
                        now = null;
                        cmd = rel ? 'l' : 'L';
                        break;
                    case 'L': To(o + new Vector2(Num(), Num())); break;
                    case 'H': To(new Vector2(o.x + Num(), at.y)); break;
                    case 'V': To(new Vector2(at.x, o.y + Num())); break;
                    case 'C':
                    case 'S':
                    {
                        Vector2 a = at, b = char.ToUpper(cmd) == 'C' ? o + new Vector2(Num(), Num()) : curved ? 2 * at - ctrl : at;
                        Vector2 c = o + new Vector2(Num(), Num()), e = o + new Vector2(Num(), Num());
                        for (int s = 1; s <= 12; s++) { float t = s / 12f, u = 1 - t; To(u * u * u * a + 3 * u * u * t * b + 3 * u * t * t * c + t * t * t * e); }
                        ctrl = c;
                        curved = true;
                        continue;
                    }
                    case 'A':
                    {
                        float rx = Num(), ry = Num();
                        Num();
                        bool large = Num() > 0.5f, sweep = Num() > 0.5f;
                        Arc(at, o + new Vector2(Num(), Num()), rx, ry, large, sweep, To);
                        break;
                    }
                    default:
                        if (now != null) all[all.Count - 1] = (now, true);
                        now = null;
                        at = start;
                        break;
                }
                curved = false;
            }
            return all;
        }

        static void Arc(Vector2 a, Vector2 b, float rx, float ry, bool large, bool sweep, Action<Vector2> to)
        {
            // Passa para um círculo de raio 1, acha o centro e volta atrás.
            Vector2 s = new Vector2(1 / rx, 1 / ry), p = Vector2.Scale(a, s), q = Vector2.Scale(b, s), mid = (p + q) / 2, half = (q - p) / 2;
            float d2 = half.sqrMagnitude, big = d2 > 1 ? Mathf.Sqrt(d2) : 1;
            float h = Mathf.Sqrt(Mathf.Max(0, big * big - d2)) / Mathf.Sqrt(Mathf.Max(1e-9f, d2));
            Vector2 side = new Vector2(-half.y, half.x) * h, c = large != sweep ? mid + side : mid - side;
            // Com o eixo y para baixo, "sweep" anda no sentido dos ângulos que crescem.
            float from = Mathf.Atan2(p.y - c.y, p.x - c.x), turn = Mathf.Atan2(q.y - c.y, q.x - c.x) - from;
            if (sweep && turn < 0) turn += 2 * Mathf.PI;
            if (!sweep && turn > 0) turn -= 2 * Mathf.PI;
            int n = Mathf.Max(3, Mathf.CeilToInt(Mathf.Abs(turn) / 0.2f));
            for (int i = 1; i <= n; i++)
            {
                float t = from + turn * i / n;
                to(i == n ? b : new Vector2((c.x + Mathf.Cos(t) * big) * rx, (c.y + Mathf.Sin(t) * big) * ry));
            }
        }
    }
}
