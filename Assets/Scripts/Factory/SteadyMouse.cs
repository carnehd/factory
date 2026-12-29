using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Factory
{
    /// <summary>
    /// A meio de um arrasto, um rato pode dizer que se largou o botão e voltar a dizer que está carregado uns milésimos depois. O mesmo
    /// acontece se outra janela ficar à frente por um instante. O jogo acabava ali o tapete ou a área e começava outra. Aqui, depois de o
    /// rato já ter andado, só conta como largado se continuar largado durante Grace. Os cliques sem arrastar não esperam nada, mas um segundo clique que
    /// venha antes de Twice é o mesmo clique a tremer: sem isto uma estrela ligava-se e desligava-se logo.
    /// Vale para tudo, porque se corrige o que o rato diz antes de alguém o ler.
    /// </summary>
    public static class SteadyMouse
    {
        /// <summary>Quanto tem de ficar largado para contar, em segundos.</summary>
        public const float Grace = 0.12f;

        /// <summary>Ninguém clica duas vezes em menos tempo do que isto, em segundos.</summary>
        public const float Twice = 0.06f;

        /// <summary>O rato dos ensaios não treme: só o ensaio disto o liga.</summary>
        public static bool withFake;
        /// <summary>Quantas vezes já se ignorou uma largada falsa.</summary>
        public static int Ignored { get; private set; }

        static Mouse mouse;
        static bool down, moved, loose, echo;
        static double upAt = -1, clicked = -1, echoAt;
        static Vector2 from, still, real;
        static InputSettings.BackgroundBehavior usual;

        /// <summary>Começa a ouvir o rato. Chamar outra vez, ao abrir outro jogo, só recomeça.</summary>
        public static void Begin()
        {
            InputSystem.onEvent -= Heard;
            InputSystem.onAfterUpdate -= After;
            Application.focusChanged -= Focus;
            (mouse, down, moved, loose, upAt) = (null, false, false, false, -1);
            (echo, clicked) = (false, -1);
            InputSystem.onEvent += Heard;
            InputSystem.onAfterUpdate += After;
            Application.focusChanged += Focus;
        }

        static double Now => Time.realtimeSinceStartupAsDouble;

        static void Heard(InputEventPtr e, InputDevice device)
        {
            if (device is not Mouse m || !(m.native || withFake) || !(e.IsA<StateEvent>() || e.IsA<DeltaStateEvent>())) return;
            if (!m.leftButton.ReadValueFromEvent(e, out float left)) return;
            if (!m.position.ReadValueFromEvent(e, out Vector2 at)) at = m.position.ReadValue();
            if (down && m != mouse) return;
            if (left > 0.5f)
            {
                if (!down && !echo && clicked >= 0 && Now - clicked < Twice)
                {
                    (echo, echoAt) = (true, Now);
                    Ignored++;
                    if (Ignored <= 50) Debug.Log($"[Rato] clique repetido ignorado, veio ao fim de {(Now - clicked) * 1000:0} ms");
                }
                // Se afinal ficou carregado, é um clique a sério que começou a tremer.
                if (echo && Now - echoAt < Grace) { m.leftButton.WriteValueIntoEvent(0f, e); return; }
                echo = false;
                if (!down) { (mouse, down, moved, from) = (m, true, false, at); }
                else if (upAt >= 0)
                {
                    Ignored++;
                    if (Ignored <= 50) Debug.Log($"[Rato] largada falsa ignorada, voltou ao fim de {(Now - upAt) * 1000:0} ms");
                }
                upAt = -1;
                if (!moved && (at - from).magnitude > Screen.height * 0.008f) { moved = true; Hold(true); }
                return;
            }
            if (echo) { (echo, clicked) = (false, Now); return; }
            if (!down) return;
            if (!moved) { (down, clicked) = (false, Now); return; }
            // Continua carregado e parado onde se largou, até se saber se foi a sério.
            if (upAt < 0) (upAt, still) = (Now, at);
            real = at;
            m.leftButton.WriteValueIntoEvent(1f, e);
            m.position.WriteValueIntoEvent(still, e);
        }

        static void After()
        {
            if (loose)
            {
                // O ponteiro volta ao sítio verdadeiro só depois de o arrasto ter acabado onde se largou.
                loose = false;
                if (mouse.added && !down) Change(false, real);
                return;
            }
            if (!down) return;
            if (!mouse.added) { Release(); return; }
            // À frente está outra janela: já não chega aviso de que se largou, por isso pergunta-se ao Windows.
            if (upAt < 0 && moved && mouse.native && !Application.isFocused && !Pressed()) (upAt, still, real) = (Now, mouse.position.ReadValue(), mouse.position.ReadValue());
            if (upAt < 0 || Now - upAt < Grace) return;
            Release();
            Change(false, still);
            loose = true;
        }

        static void Release()
        {
            if (moved) Hold(false);
            (down, moved, upAt) = (false, false, -1);
        }

        static void Change(bool left, Vector2 at)
        {
            try
            {
                mouse.CopyState(out MouseState s);
                s = s.WithButton(MouseButton.Left, left);
                (s.position, s.delta, s.scroll) = (at, Vector2.zero, Vector2.zero);
                InputState.Change(mouse, s);
            }
            catch (System.Exception e)
            {
                // Antes largar tudo do que ficar com o botão preso.
                Debug.LogWarning("[Rato] " + e.Message);
                InputSystem.ResetDevice(mouse);
            }
        }

        /// <summary>Durante um arrasto, perder a janela por um instante não larga o rato.</summary>
        static void Hold(bool on)
        {
            var s = InputSystem.settings;
            if (on) usual = s.backgroundBehavior;
            s.backgroundBehavior = on ? InputSettings.BackgroundBehavior.IgnoreFocus : usual;
        }

        static void Focus(bool on)
        {
            if (on || !down || !moved) return;
            Debug.Log("[Rato] outra janela ficou à frente a meio de um arrasto");
            // As teclas é que não podem ficar presas.
            if (Keyboard.current != null) InputSystem.ResetDevice(Keyboard.current);
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int what);
        /// <summary>O botão principal está mesmo carregado. Quem usa o rato com a mão esquerda tem os botões trocados.</summary>
        static bool Pressed() => (GetAsyncKeyState(GetSystemMetrics(23) != 0 ? 2 : 1) & 0x8000) != 0;
#else
        static bool Pressed() => true;
#endif
    }
}
