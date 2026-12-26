using System;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// A manutenção na própria máquina: a torre e o garfo abertos entram no lugar dos do braço dela, com a cor dele, e ao lado aparece um
    /// carrinho com as peças novas. O rolamento e o motor também se trocam. Há um só, que passa de máquina para máquina.
    /// </summary>
    public sealed partial class RealService
    {
        static RealService one;
        /// <summary>O modelo do jogo. Molda-se da primeira vez que faz falta.</summary>
        internal static RealService Game => one != null && one.t ? one : one = new RealService();

        readonly Transform cart;
        /// <summary>A torre, o garfo, e a tinta deles, que muda com a máquina.</summary>
        readonly Transform tower, prongs;
        /// <summary>Por zona, o aspeto da peça que está no braço: 0 boa e 1 gasta.</summary>
        readonly Transform[,] looks = new Transform[Zones, 2];
        RobotArm host;

        RealService()
        {
            t = new GameObject("Manutenção").transform;
            Transform Made(string name, Action<Link> make)
            {
                var k = new Link(name, t);
                make(k);
                Triangles += k.Show();
                return k.t;
            }
            tower = turret = Made("Torre aberta", k => Turret(k, false));
            prongs = fore = Made("Garfo aberto", Fork);
            cart = Made("Carrinho", Cart);
            Parts();
            // Cada peça do braço tem os dois aspetos, e mostra-se o que ela merece.
            Transform Both(int zone, Transform good, Transform worn)
            {
                var h = new GameObject(Balance.ArmParts[zone]).transform;
                h.SetParent(t, false);
                (looks[zone, 0], looks[zone, 1]) = (good, worn);
                foreach (var l in new[] { good, worn }) { l.SetParent(h, false); l.localPosition = Vector3.zero; l.localRotation = Quaternion.identity; }
                return h;
            }
            belt.t[1] = Both(Wrist, Made("Correia boa", k => Belt(k, false)), belt.t[1]);
            void Loose(Link k, bool worn) => Race(k, -Z * 0.1f, X, Z, worn);
            ring.t[0] = Made("Rolamento novo", k => Loose(k, false));
            ring.t[1] = Both(Shoulder, Made("Rolamento bom", k => Loose(k, false)), Old(Made("Rolamento gasto", k => Loose(k, true)), new Color(0.36f, 0.2f, 0.11f)));
            spareMotor = Made("Motor novo", MotorBody);
            pieces[Motor].t = Both(Motor, pieces[Motor].t, Old(Made("Motor gasto", MotorBody), new Color(0.24f, 0.17f, 0.12f)));
            t.gameObject.SetActive(false);
        }

        /// <summary>O mesmo modelo, sujo e com ferrugem.</summary>
        static Transform Old(Transform of, Color tint)
        {
            foreach (var r in of.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.name is "Label") { r.enabled = false; continue; }
                var m = new Material(r.sharedMaterial) { name = r.sharedMaterial.name + " gasto" };
                m.SetColor("_BaseColor", Color.Lerp(m.GetColor("_BaseColor"), tint, 0.75f));
                if (m.HasProperty("_Dirt")) m.SetFloat("_Dirt", 0.85f);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.16f);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", m.GetFloat("_Metallic") * 0.4f);
                r.sharedMaterial = m;
            }
            return of;
        }

        /// <summary>Entra no braço de uma máquina, já parado no sítio da manutenção.</summary>
        /// <param name="home">O corpo da máquina.</param>
        /// <param name="bench">Onde fica o carrinho, a contar do pé do braço.</param>
        /// <param name="worn">Que peças estão gastas.</param>
        internal void Enter(RobotArm arm, Transform home, Vector3 bench, Func<int, bool> worn)
        {
            Leave();
            host = arm;
            t.gameObject.SetActive(true);
            t.SetParent(home, false);
            t.localPosition = arm.foot;
            t.localRotation = Quaternion.identity;
            void Join(Transform part, Transform to)
            {
                part.SetParent(to, false);
                part.localPosition = Vector3.zero;
                part.localRotation = Quaternion.identity;
                part.localScale = Vector3.one;
                foreach (var r in part.GetComponentsInChildren<MeshRenderer>()) if (r.name == "Yellow") r.sharedMaterial = Part.Paint(arm.Paint);
            }
            Join(tower, arm.Turret);
            Join(prongs, arm.Fork);
            arm.Open(true);
            benchAt = bench;
            cart.localPosition = bench;
            belt.now = ring.now = 1;
            // Depois de trocado, o motor do carrinho é o que veio do braço: volta cada um ao seu lugar.
            if (spareMotor == looks[Motor, 0].parent) (spareMotor, pieces[Motor].t) = (pieces[Motor].t, spareMotor);
            for (int z = 0; z < Zones; z++) for (int i = 0; i < 2; i++) looks[z, i].gameObject.SetActive(worn(z) == (i == 1));
            foreach (var at in new[] { t, tower, prongs }) foreach (var c in at.GetComponentsInChildren<Transform>(true)) c.gameObject.layer = home.gameObject.layer;
            Seats();
            Reset();
        }

        /// <summary>Sai do braço, que volta a ter as partes dele.</summary>
        internal void Leave()
        {
            Stop();
            if (host == null) return;
            tower.SetParent(t, false);
            prongs.SetParent(t, false);
            if (host.Root) host.Open(false);
            host = null;
            t.SetParent(Factory.Game.I.world, false);
            t.gameObject.SetActive(false);
            (deny, price, changed) = (null, null, null);
        }

        // ---------- Carrinho ----------

        /// <summary>Carrinho de ferramentas vermelho, com três gavetas, uma prateleira em baixo, pega e quatro rodas. Cabe numa célula.</summary>
        static void Cart(Link k)
        {
            const float deep = 0.6f, wide = 0.98f, low = 0.2f;
            k.On("RealRed", default, X, Z, Y).Plate(Mold.Rect(deep, wide, 0.018f, 4), Top - 0.034f, Top - 0.004f, 0.004f, 1);
            k.On(Rubber, default, X, Z, Y).Plate(Mold.Rect(deep - 0.05f, wide - 0.05f, 0.01f), Top - 0.005f, Top + 0.0062f, 0.001f);
            // Rebordo, para nada rolar para o chão.
            foreach (int s in Sides)
            {
                k.On("RealRed", new Vector3(s * (deep / 2 - 0.006f), Top + 0.004f, 0), X, Y, Z).Plate(Mold.Rect(0.01f, 0.03f, 0.003f), -wide / 2 + 0.012f, wide / 2 - 0.012f, 0.001f, 1);
                k.On("RealRed", new Vector3(0, Top + 0.004f, s * (wide / 2 - 0.006f)), Z, Y, X).Plate(Mold.Rect(0.01f, 0.03f, 0.003f), -deep / 2 + 0.012f, deep / 2 - 0.012f, 0.001f, 1);
            }
            k.On("RealRed", default, X, Z, Y).Plate(Mold.Rect(deep - 0.02f, wide - 0.02f, 0.014f, 4), low - 0.022f, low, 0.003f, 1);
            k.On(Rubber, default, X, Z, Y).Plate(Mold.Rect(deep - 0.09f, wide - 0.09f, 0.008f), low, low + 0.003f, 0.001f);
            foreach (int a in Sides)
                foreach (int b in Sides)
                {
                    Vector3 leg = new Vector3(a * (deep / 2 - 0.028f), 0, b * (wide / 2 - 0.028f));
                    k.On(Dark, leg, X, Z, Y).Plate(Mold.Rect(0.034f, 0.034f, 0.006f, 4), low - 0.03f, Top - 0.03f, 0.001f, 1);
                    foreach (float y in new[] { low - 0.011f, Top - 0.019f }) k.On(Bolt, leg + new Vector3(a * 0.0275f, y, 0), Z, Y, X * a).Bolt(0.011f, y * 90 + b);
                    // Roda giratória: forquilha, pneu e cubo.
                    Vector3 hub = leg + new Vector3(0, 0.062f, b * 0.018f);
                    k.On(Bolt, leg, X, Z, Y).Turn(20, (0.13f, 0), (0.13f, 0.03f), (0.142f, 0.03f), (0.142f, 0.012f), (0.172f, 0.012f), (0.172f, 0));
                    foreach (int s in Sides) k.On(Steel, hub + X * (s * 0.0215f), Z, Y, X * s).Plate(Mold.Round(5, (-0.016f, -0.014f, 0.012f), (0.016f, -0.014f, 0.012f), (0.022f, 0.074f, 0.004f), (-0.03f, 0.074f, 0.004f)), 0, 0.003f, 0.0008f, 1);
                    k.On(Rubber, hub, Z, Y, X).Turn(36, (-0.0165f, 0), (-0.0165f, 0.052f), (-0.013f, 0.0605f), (0, 0.062f), (0.013f, 0.0605f), (0.0165f, 0.052f), (0.0165f, 0));
                    foreach (int s in Sides) k.On(Alu, hub + X * (s * 0.0166f), Z, Y, X * s).Turn(28, (0, 0.038f), (0.0015f, 0.036f), (0.0015f, 0.012f), (0.006f, 0.0105f), (0.006f, 0));
                }
            // Três gavetas, abertas para o lado de quem trabalha.
            Vector3 box = new Vector3(0, 0, 0.12f);
            k.On("RealRed", box, X, Z, Y).Plate(Mold.Rect(deep - 0.05f, 0.62f, 0.008f), 0.4f, Top - 0.036f, 0.002f, 1);
            for (int i = 0; i < 3; i++)
            {
                Vector3 f = box + new Vector3(-(deep - 0.05f) / 2, 0.458f + i * 0.118f, 0);
                k.On("RealCabinet", f, Z, Y, -X).Plate(Mold.Rect(0.59f, 0.106f, 0.006f), 0, 0.013f, 0.002f, 1);
                k.On(Steel, f + Y * 0.026f, Z, Y, -X).Pipe(0.0045f, 0.012f, new Vector3(-0.2f, 0, 0.012f), new Vector3(-0.2f, 0, 0.034f), new Vector3(0.2f, 0, 0.034f), new Vector3(0.2f, 0, 0.012f));
            }
            // Pega na ponta.
            float end = -wide / 2;
            k.On(Black, default, X, Y, Z).Pipe(0.011f, 0.03f, new Vector3(-0.2f, Top - 0.03f, end), new Vector3(-0.2f, Top + 0.03f, end - 0.055f), new Vector3(0.2f, Top + 0.03f, end - 0.055f), new Vector3(0.2f, Top - 0.03f, end));
            // Cartão claro para a correia, e o prato das porcas.
            Vector3 toMe = -BenchAt;
            k.On("RealCard", BeltRest + toMe - Y * (BeltHalf + 0.0025f), new Vector3(0.995f, 0, 0.1f), new Vector3(-0.1f, 0, 0.995f), Y).Plate(Mold.Rect(0.125f, 0.115f, 0.004f), 0, 0.0024f, 0.0008f);
            k.On("RealInox", DishAt + toMe, X, Z, Y).Turn(64, (0, 0), (0, 0.082f), (0.0015f, 0.0865f), (0.019f, 0.1045f), (0.0205f, 0.1085f), (0.0222f, 0.109f), (0.0225f, 0.1075f), (0.0215f, 0.1035f), (0.004f, 0.0855f), (0.0022f, 0.081f), (0.0018f, 0.0775f), (0.0018f, 0));
        }
    }
}
