using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Key = Factory.ForkliftConsole.Key;

namespace Factory
{
    /// <summary>
    /// Empilhadoras da zona de testes: escolher uma, vê-la a trabalhar sozinha, ou entrar no posto dela e conduzi-la com o
    /// teclado, ou com o rato nos botões e no ecrã do próprio modelo.
    /// </summary>
    public sealed class DriveBench
    {
        /// <summary>Ângulo de visão de quem conduz, e distância a que começa a ver: tem o ecrã a menos de um metro.</summary>
        const float DriverFov = 66, DriverNear = 0.04f;

        /// <summary>Ângulo para baixo com que se começa, para se ver o ecrã e os garfos.</summary>
        public const float Down = 19;

        readonly Game game;
        readonly Vector3 stage;
        readonly System.Action<bool> quiet;
        /// <summary>No jogo não há barra para escolher: entra-se numa empilhadora da fábrica, e ao sair acaba.</summary>
        readonly bool inGame;
        public readonly ForkliftYard yard;
        readonly float fov, near;
        readonly AudioSource horn;

        /// <summary>Empilhadora escolhida, ou -1, e se vai alguém nela.</summary>
        public int Chosen { get; private set; } = -1;
        public bool Seated { get; private set; }
        public ForkliftDriver Truck => Chosen < 0 ? null : yard.trucks[Chosen];
        /// <summary>Comandos postos por um ensaio, em vez do teclado.</summary>
        public ForkliftDriver.Controls? forced;
        Vector3 seen;
        float turn, tip, zoom = 1, around = 25, above = 22;
        Key held = Key.Nenhum;

        VisualElement bar, wheel;
        readonly List<Button> pick = new List<Button>();
        Label about, keys, hint;
        Button mode, mode2;
        readonly List<VisualElement> mine = new List<VisualElement>();

        /// <param name="quiet">Esconde os outros painéis enquanto se conduz.</param>
        public DriveBench(Game game, Transform stage, ForkliftYard yard, System.Action<bool> quiet, bool inGame = false)
        {
            this.inGame = inGame;
            (this.game, this.stage, this.yard, this.quiet) = (game, stage.position, yard, quiet);
            (fov, near) = (game.rig.cam.fieldOfView, game.rig.cam.nearClipPlane);
            horn = new GameObject("Buzina").AddComponent<AudioSource>();
            horn.transform.SetParent(yard.t, false);
            (horn.clip, horn.loop, horn.volume, horn.playOnAwake) = (Beep(), true, 0.25f, false);
        }

        /// <summary>Buzina de dois tons, que se repete sem emenda.</summary>
        static AudioClip Beep()
        {
            const int rate = 44100, n = rate / 10;
            var d = new float[n];
            for (int i = 0; i < n; i++)
                foreach (int f in new[] { 400, 500 })
                    for (int h = 1; h <= 5; h += 2) d[i] += Mathf.Sin(i * Mathf.PI * 2 * f * h / rate) / (h * h) * 0.4f;
            var c = AudioClip.Create("Buzina", n, 1, rate, false);
            c.SetData(d, 0);
            return c;
        }

        // ---------- Interface ----------

        static readonly Dictionary<Key, string> Names = new Dictionary<Key, string>
        {
            [Key.Sobe] = "Subir os garfos", [Key.Desce] = "Descer os garfos", [Key.Modo] = "Automático ou manual", [Key.Velocidade] = "Rapidez", [Key.Luzes] = "Faróis", [Key.Buzina] = "Buzina",
            [Key.Emergência] = "Parar já, ou soltar", [Key.Auto] = "Anda sozinha", [Key.Manual] = "Conduzes tu", [Key.Lenta] = "Devagar", [Key.Média] = "Normal", [Key.Rápida] = "Depressa", [Key.Fora] = "Vista de fora ou de dentro", [Key.Sair] = "Sair da empilhadora"
        };

        public void BuildUi(VisualElement ui)
        {
            VisualElement Panel(float width)
            {
                var p = Ui.Box("panel");
                p.style.position = Position.Absolute;
                (p.style.bottom, p.style.left, p.style.width) = (18, Length.Percent(50), width);
                p.style.translate = new Translate(Length.Percent(-50), 0);
                (p.style.paddingLeft, p.style.paddingRight, p.style.paddingTop, p.style.paddingBottom) = (15, 15, 10, 12);
                ui.Add(p);
                mine.Add(p);
                return p;
            }
            bar = Panel(700);
            bar.Add(Ui.Text("Empilhadoras", "section"));
            var row = Ui.Box("row", "segment", "tight");
            for (int i = 0; i < yard.trucks.Count; i++)
            {
                int n = i;
                pick.Add(Ui.Button(yard.trucks[i].model.spec.name, () => Look(n), "small"));
                row.Add(pick[i]);
            }
            bar.Add(row);
            bar.Add(about = Ui.Text("Escolhe uma para a veres trabalhar ou para a conduzires.", "muted", "wrap"));
            row = Ui.Box("row", "segment", "tight");
            row.style.marginTop = 6;
            row.Add(Ui.Button("Conduzir", () => Enter(Mathf.Max(0, Chosen)), "small", "primary"));
            row.Add(mode = Ui.Button("", Swap, "small"));
            row.Add(Ui.Button("Todas sozinhas", AllAuto, "small"));
            bar.Add(row);
            if (inGame) bar.style.display = DisplayStyle.None;

            // Em cima à esquerda, que é onde menos tapa: o ecrã do posto fica em baixo à direita.
            wheel = Panel(300);
            (wheel.style.bottom, wheel.style.top, wheel.style.left, wheel.style.translate) = (StyleKeyword.Auto, 18, 18, new Translate(0, 0));
            wheel.Add(keys = Ui.Text("", "muted", "wrap"));
            row = Ui.Box("row", "segment", "tight");
            row.style.marginTop = 6;
            wheel.Add(mode2 = Ui.Button("", Swap, "small"));
            row.Add(Ui.Button("Vista", () => Truck?.Press(Key.Fora), "small"));
            row.Add(Ui.Button("Sair", Leave, "small"));
            wheel.Add(row);
            hint = Ui.Text("", "sr-tag");
            hint.pickingMode = PickingMode.Ignore;
            ui.Add(hint);
            mine.Add(hint);
            hint.style.display = wheel.style.display = DisplayStyle.None;
            Named();
        }

        void Swap()
        {
            if (Truck == null) Look(0);
            Truck.SetAuto(!Truck.Auto);
        }

        public void AllAuto()
        {
            foreach (var d in yard.trucks) { if (d.Stopped) d.Press(Key.Emergência); d.SetAuto(true); }
        }

        void Named()
        {
            string to = Truck == null || Truck.Auto ? "Passar a manual" : "Passar a automático";
            if (mode.text != to) mode.text = mode2.text = to;
        }

        public void Show(bool on)
        {
            if (!on) Leave();
            yard.t.gameObject.SetActive(on);
            bar.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Mostra ou esconde a barra de baixo.</summary>
        public void Bar(bool on) => bar.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        // ---------- Ver e entrar ----------

        /// <summary>Mostra uma empilhadora de perto, e a vista passa a acompanhá-la.</summary>
        public void Look(int i)
        {
            Choose(i);
            seen = Truck.at;
            game.rig.ShowFrom(stage + seen + Vector3.up * 1.05f, Far, Side(), 17);
        }

        const float Far = 7.5f;

        /// <summary>Lado de onde se vê a empilhadora sem nada à frente, dentro do pavilhão. De frente, se puder ser.</summary>
        float Side()
        {
            float best = Truck.yaw + 145, least = 99;
            foreach (float a in new[] { 145f, -145, 120, -120, 170, -170, 90, -90, 50, -50, 25, -25 })
            {
                float yaw = Truck.yaw + a, hits = 0;
                Vector3 back = -(Quaternion.Euler(17, yaw, 0) * Vector3.forward);
                for (float d = 1.6f; d <= Far; d += 0.3f)
                {
                    Vector3 p = Truck.at + Vector3.up * 1.05f + back * d;
                    if (p.x < yard.room.xMin + 0.5f || p.x > yard.room.xMax - 0.5f || p.z < yard.room.yMin + 0.5f || p.z > yard.room.yMax - 0.5f) hits += 2;
                    foreach (var w in yard.walls) if (p.y < w.y1 && w.Has(new Vector2(p.x, p.z), 0.4f)) { hits++; break; }
                }
                if (hits < least) (least, best) = (hits, yaw);
            }
            return best;
        }

        void Choose(int i)
        {
            Chosen = i;
            for (int k = 0; k < pick.Count; k++) pick[k].EnableInClassList("on", k == i);
            about.text = i < 0 ? "Escolhe uma para a veres trabalhar ou para a conduzires." : yard.trucks[i].model.spec.text;
        }

        /// <summary>Deixa de acompanhar, porque se escolheu outra vista.</summary>
        public void Forget() { if (!Seated) Choose(-1); }

        public void Enter(int i)
        {
            if (Seated) Leave();
            Choose(i);
            Seated = true;
            Truck.SetAuto(false);
            Truck.seated = true;
            Truck.outside = false;
            (turn, tip, zoom, held) = (0, 0, 1, Key.Nenhum);
            var s = Truck.model.spec;
            keys.text = $"W S: andar\nA D: virar\nR F: garfos{(s.extra == null ? "" : $"\nQ E: {char.ToLower(s.extra[0])}{s.extra.Substring(1)}")}\nEspaço: travar\nH: buzina, L: luzes\nM: automático\nC: vista de fora, B: olhar para trás\nBotão direito: olhar à volta\nO ecrã e os botões carregam-se com o rato.";
            wheel.style.display = DisplayStyle.Flex;
            bar.style.display = DisplayStyle.None;
            quiet(true);
            Sit(0);
        }

        public void Leave()
        {
            if (!Seated) return;
            var d = Truck;
            (d.hands, d.seated, d.outside, d.horn) = (default, false, false, false);
            if (d.Lights) d.Press(Key.Luzes);
            d.model.Console.Press(Key.Nenhum, Key.Nenhum);
            horn.Stop();
            Seated = false;
            (game.rig.cam.fieldOfView, game.rig.cam.nearClipPlane) = (fov, near);
            if (inGame)
            {
                foreach (var e in mine) e.RemoveFromHierarchy();
                quiet(false);
                return;
            }
            hint.style.display = wheel.style.display = DisplayStyle.None;
            bar.style.display = DisplayStyle.Flex;
            quiet(false);
            Look(Chosen);
        }

        // ---------- A cada instante ----------

        /// <param name="over">O rato está por cima de um painel.</param>
        /// <param name="deaf">Num ensaio: o rato e o teclado não contam.</param>
        public void Tick(float dt, bool running, bool over, bool deaf)
        {
            if (!yard.t.gameObject.activeSelf) return;
            if (Seated && !deaf) Listen(over);
            if (Seated && forced != null) Truck.hands = forced.Value;
            // Em passos curtos, para não atravessar nada se uma imagem demorar mais.
            for (float left = Mathf.Min(dt, 0.2f); left > 0; left -= 0.04f) yard.Tick(Mathf.Min(left, 0.04f), running);
            Named();
            if (Seated) Sit(dt);
            else if (Chosen >= 0)
            {
                game.rig.Follow(game.rig.Seen.pivot + Truck.at - seen);
                seen = Truck.at;
            }
        }

        void Listen(bool over)
        {
            var d = Truck;
            var kb = Keyboard.current;
            var c = new ForkliftDriver.Controls();
            bool beep = false;
            float Two(bool up, bool down) => (up ? 1 : 0) - (down ? 1 : 0);
            if (kb != null)
            {
                c.go = Two(kb.wKey.isPressed || kb.upArrowKey.isPressed, kb.sKey.isPressed || kb.downArrowKey.isPressed);
                c.turn = Two(kb.dKey.isPressed || kb.rightArrowKey.isPressed, kb.aKey.isPressed || kb.leftArrowKey.isPressed);
                c.lift = Two(kb.rKey.isPressed, kb.fKey.isPressed);
                c.extra = Two(kb.eKey.isPressed, kb.qKey.isPressed);
                c.brake = kb.spaceKey.isPressed;
                beep = kb.hKey.isPressed;
                if (kb.mKey.wasPressedThisFrame) d.Press(Key.Modo);
                if (kb.lKey.wasPressedThisFrame) d.Press(Key.Luzes);
                if (kb.cKey.wasPressedThisFrame) d.Press(Key.Fora);
                if (kb.bKey.wasPressedThisFrame) turn = Mathf.Abs(turn) > 90 ? 0 : 160;
                if (kb.escapeKey.wasPressedThisFrame) { Leave(); return; }
            }
            var mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 at = mouse.position.ReadValue(), by = mouse.delta.ReadValue();
                var ray = game.rig.cam.ScreenPointToRay(at);
                var under = over || d.outside ? Key.Nenhum : d.model.Console.Pick(ray);
                if (mouse.leftButton.wasPressedThisFrame) { held = under; Click(under); if (!Seated) return; }
                if (!mouse.leftButton.isPressed) held = Key.Nenhum;
                Hold(held, ref c, ref beep);
                d.model.Console.Press(held, under);
                Tell(under, at);
                if (mouse.rightButton.isPressed && !mouse.rightButton.wasPressedThisFrame)
                {
                    if (d.outside) (around, above) = (around + by.x * 0.25f, Mathf.Clamp(above - by.y * 0.2f, 4, 70));
                    else (turn, tip) = (Mathf.Clamp(turn + by.x * 0.16f, -170, 170), Mathf.Clamp(tip - by.y * 0.14f, -55, 55));
                }
                float scroll = mouse.scroll.ReadValue().y;
                if (!over && scroll != 0) zoom = Mathf.Clamp(zoom * Mathf.Pow(0.9f, Mathf.Sign(scroll)), 0.4f, d.outside ? 2 : 1.2f);
            }
            d.hands = c;
            d.horn = beep;
            if (beep != horn.isPlaying) { if (beep) horn.Play(); else horn.Stop(); }
        }

        static void Hold(Key key, ref ForkliftDriver.Controls c, ref bool beep)
        {
            if (key == Key.Sobe) c.lift = 1;
            if (key == Key.Desce) c.lift = -1;
            if (key == Key.Mais) c.extra = 1;
            if (key == Key.Menos) c.extra = -1;
            beep |= key == Key.Buzina;
        }

        /// <summary>Carrega num botão do posto.</summary>
        public void Click(Key key)
        {
            if (key == Key.Sair) Leave(); else Truck.Press(key);
        }

        /// <summary>O nome do botão, ao lado do rato.</summary>
        void Tell(Key key, Vector2 at)
        {
            string s = key is Key.Mais or Key.Menos ? Truck.model.spec.extra ?? "Esta não tem outro movimento" : Names.TryGetValue(key, out var n) ? n : "";
            hint.style.display = s == "" ? DisplayStyle.None : DisplayStyle.Flex;
            if (s == "" || hint.panel == null) return;
            var p = RuntimePanelUtils.ScreenToPanel(hint.panel, new Vector2(at.x, Screen.height - at.y));
            (hint.text, hint.style.left, hint.style.top) = (s, p.x, p.y - 30);
        }

        /// <summary>Põe a câmara nos olhos de quem conduz, ou atrás da empilhadora.</summary>
        void Sit(float dt)
        {
            var (d, cam) = (Truck, game.rig.cam);
            var body = Quaternion.Euler(0, d.yaw, 0);
            if (d.outside)
            {
                var q = body * Quaternion.Euler(above, around, 0);
                Vector3 to = d.at + Vector3.up * 1.1f, p = to - q * Vector3.forward * (6.5f * zoom);
                p = new Vector3(Mathf.Clamp(p.x, yard.room.xMin + 0.5f, yard.room.xMax - 0.5f), p.y, Mathf.Clamp(p.z, yard.room.yMin + 0.5f, yard.room.yMax - 0.5f));
                cam.transform.SetPositionAndRotation(stage + p, Quaternion.LookRotation(to - p));
                (cam.fieldOfView, cam.nearClipPlane) = (50, 0.1f);
                return;
            }
            // Os garfos levam a atenção: olha um pouco para cima quando sobem. A cabeça chega-se ao lado para ver atrás.
            float lean = Mathf.Clamp(turn / 90, -1, 1) * 0.1f;
            float up = Mathf.Clamp(d.Lift - 1.5f, 0, 2) * 8;
            var look = body * Quaternion.Euler(Mathf.Clamp(Down + tip - up, -70, 75), turn, 0);
            cam.transform.SetPositionAndRotation(stage + d.at + body * (d.model.spec.eye + new Vector3(lean, 0, 0)), look);
            (cam.fieldOfView, cam.nearClipPlane) = (DriverFov * Mathf.Min(zoom, 1.2f), DriverNear);
        }

        /// <summary>Para os ensaios: para onde se olha.</summary>
        public void Glance(float turn, float tip, float zoom = 1) => (this.turn, this.tip, this.zoom) = (turn, tip, zoom);
    }
}
