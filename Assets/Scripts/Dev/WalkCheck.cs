using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>Ensaio de andar a pé na zona de testes. Corre com o do tapete, ou só ele com -so-andar.</summary>
    static class WalkCheck
    {
        public static IEnumerator Run(RealBeltBench b, string folder, Action<string> fail)
        {
            b.Show(true);
            var (d, w) = (b.Drive, b.Walk);
            var yard = d.yard;
            d.AllAuto();
            IEnumerator Shot(string name)
            {
                for (int i = 0; i < 4; i++) yield return null;
                if (folder == null) yield break;
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
                yield return new WaitForSeconds(0.2f);
            }
            b.Look(RealBeltBench.View.Geral);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            w.Enter();
            Debug.Log($"[Tapete] A pé: começa em {w.At}, {clock.ElapsedMilliseconds} ms a preparar");
            if (w.Blocked(w.At)) fail("a pé: começa dentro de alguma coisa");
            b.Tick(0.04f);
            yield return Shot("pe-linha");

            // Braços e pernas: chegam ao sítio, os pés não entram no chão e não ficam parados a andar.
            foreach (var (name, go, run, crouch, tip) in new[] { ("pe-parado", 0f, false, false, 62f), ("pe-andar", 1f, false, false, 14f), ("pe-correr", 1f, true, false, 14f), ("pe-pernas", 1f, false, false, 62f), ("pe-baixado", 0f, false, true, 50f), ("pe-maos", 1f, false, false, 36f) })
            {
                w.Enter();
                w.forced = new WalkBench.Controls { go = new Vector2(0, go), run = run, crouch = crouch };
                w.Turn(new Vector2(0, 300));
                w.Turn(new Vector2(0, -80 - tip));
                float low = 9, step = 0, miss = 0, front = -9, side = 9, against = 0;
                for (int i = 0; i < 100; i++)
                {
                    // No mesmo sítio, para não bater em nada.
                    w.Put(new Vector3(yard.LaneX(2) + 2.4f, 0, -13.4f));
                    b.Tick(0.0167f);
                    for (int s = 0; s < 2; s++) low = Mathf.Min(low, w.body.Boot(s).y - RealBeltBench.Stage.y);
                    step = Mathf.Max(step, (w.body.Boot(0) - w.body.Boot(1)).magnitude);
                    miss = Mathf.Max(miss, w.body.Missed);
                    Vector3 Own(Vector3 p) => w.body.t.InverseTransformPoint(p);
                    // Primeiro acaba o movimento que vinha de antes.
                    if (i < 30) continue;
                    for (int s = 0; s < 2; s++) { front = Mathf.Max(front, Own(w.body.Hand(s)).z); side = Mathf.Min(side, Mathf.Abs(Own(w.body.Hand(s)).x)); }
                    against += (Own(w.body.Hand(0)).z - Own(w.body.Hand(1)).z) * (Own(w.body.Boot(0)).z - Own(w.body.Boot(1)).z);
                }
                if (low < 0.09f || miss > 0.001f || go > 0 && step < 0.45f || go == 0 && !crouch && step > 0.3f) fail($"a pé, {name}: tornozelo a {low:0.000}, passo {step:0.00}, erro {miss:0.0000}");
                // Um homem anda com os braços ao lado do corpo, ao contrário das pernas, e não esticados à frente.
                if (!crouch && (front > (run ? 0.32f : 0.2f) || side < 0.17f) || go > 0 && against >= 0) fail($"a pé, {name}: mãos a {front:0.00} m para a frente e {side:0.00} para o lado, {(against < 0 ? "ao contrário das" : "com as")} pernas");
                yield return Shot(name);
                if (name is "pe-parado" or "pe-andar" or "pe-correr")
                    for (int i = 0; i < 3; i++)
                    {
                        for (int k = 0; k < (run ? 9 : 14); k++) { w.Put(new Vector3(yard.LaneX(2) + 2.4f, 0, -13.4f)); b.Tick(0.0167f); }
                        var body = w.body.t;
                        var other = new GameObject("De fora").AddComponent<Camera>();
                        other.CopyFrom(Camera.main);
                        (other.depth, other.fieldOfView) = (Camera.main.depth + 1, 48);
                        var eye = other.transform;
                        eye.position = body.TransformPoint(i == 2 ? new Vector3(0.9f, 1.3f, 2.2f) : new Vector3(2.4f, 1.1f, 0));
                        eye.LookAt(body.TransformPoint(new Vector3(0, 0.85f, 0)));
                        yield return Shot($"{name}-fora-{i}");
                        UnityEngine.Object.Destroy(other.gameObject);
                    }
            }
            w.forced = null;
            Debug.Log($"[Tapete] A pé: corpo com {w.body.Triangles} triângulos, mãos feitas em {Factory.WalkHand.Took} ms");
            w.Leave();
            b.Look(RealBeltBench.View.Geral);
            w.Enter();

            // Onde se chega a andar, a partir dali.
            const float cell = 0.2f;
            int nx = (int)(yard.room.width / cell), nz = (int)(yard.room.height / cell), open = 0;
            Vector3 Spot(int i) => new Vector3(yard.room.xMin + (i % nx + 0.5f) * cell, 0, yard.room.yMin + (i / nx + 0.5f) * cell);
            var free = new bool[nx * nz];
            for (int i = 0; i < free.Length; i++) if (free[i] = !w.Blocked(Spot(i))) open++;
            var seen = new HashSet<int>();
            var next = new Queue<int>();
            int start = (int)((w.At.z - yard.room.yMin) / cell) * nx + (int)((w.At.x - yard.room.xMin) / cell);
            foreach (int o in new[] { 0, 1, -1, nx, -nx }) if (free[start + o] && seen.Add(start + o)) next.Enqueue(start + o);
            while (next.Count > 0)
            {
                int i = next.Dequeue();
                foreach (int o in new[] { 1, -1, nx, -nx }) { int j = i + o; if (j >= 0 && j < free.Length && Mathf.Abs(j % nx - i % nx) < 2 && free[j] && seen.Add(j)) next.Enqueue(j); }
            }
            Debug.Log($"[Tapete] A pé: {open * 100 / free.Length}% do chão livre, chega-se a {seen.Count * 100 / Mathf.Max(1, open)}% dele");
            if (seen.Count < open * 0.95f) fail($"a pé: só se chega a {seen.Count * 100 / Mathf.Max(1, open)}% do chão livre");
            foreach (var (name, p) in new[] { ("a entrada", new Vector3(-3.5f, 0, 1.2f)), ("a serra", new Vector3(1.6f, 0, 0.4f)), ("a cabine", new Vector3(-2, 0, -3.5f)), ("a misturadora", new Vector3(3.7f, 0, -6)), ("o controlo", new Vector3(2.5f, 0, -11)), ("as estantes", new Vector3(14, 0, -3)), ("o pátio", new Vector3(yard.LaneX(2), 0, -23)) })
            {
                bool got = false;
                foreach (int i in seen) if ((Spot(i) - p).magnitude < 1.6f) { got = true; break; }
                if (!got) fail($"a pé: não se chega perto de {name}");
            }

            // Anda ao acaso, a correr, e nunca entra em nada.
            var dice = new System.Random(5);
            float walked = 0;
            for (int i = 0; i < 4000; i++)
            {
                if (i % 40 == 0) w.Turn(new Vector2((float)dice.NextDouble() * 220 - 110, 0));
                w.forced = new WalkBench.Controls { go = new Vector2(i % 160 < 40 ? 1 : 0, 1), run = i % 80 < 60 };
                Vector3 was = w.At;
                b.Tick(0.04f);
                walked += (w.At - was).magnitude;
                if (w.Blocked(w.At) && !Touched(yard, w.At)) { fail($"a pé: ficou dentro de alguma coisa em {w.At}"); break; }
                if (i % 60 == 0) yield return null;
            }
            w.forced = null;
            Debug.Log($"[Tapete] A pé: andou {walked:0} m ao acaso, acabou em {w.At}");
            if (walked < 120) fail($"a pé: ficou preso, só andou {walked:0} m");

            // De frente para uma empilhadora a trabalhar: para, não passa por cima.
            w.Leave();
            if (w.On || yard.person != null || Mathf.Abs(Game.I.rig.cam.fieldOfView - 34) > 0.01f) fail("a pé: sair não deixa tudo como estava");
            Game.I.rig.ShowFrom(RealBeltBench.Stage + new Vector3(yard.LaneX(0), 0, -23.2f), 6, 180, 20);
            w.Enter();
            Vector3 stood = w.At;
            for (int i = 0; i < 1500; i++)
            {
                b.Tick(0.04f);
                foreach (var t in yard.trucks) foreach (var s in t.Now) if (s.y0 < 1.7f && new ForkliftYard.Slab(new Vector2(w.At.x, w.At.z), Vector2.one * 0.15f, 0, 0, 1.75f).Hits(s)) { fail($"a pé: {t.model.spec.name} passou por cima de quem lá está"); i = 9999; break; }
                if (i % 60 == 0) yield return null;
            }
            Debug.Log($"[Tapete] A pé: à frente das empilhadoras 60 s, saiu do sítio {(w.At - stood).magnitude:0.00} m");

            // Entrar numa, e voltar a estar a pé.
            for (int n = 0; n < yard.trucks.Count; n++)
            {
                var t = yard.trucks[n];
                w.Leave();
                t.SetAuto(false);
                Vector3 mid = t.at + Quaternion.Euler(0, t.yaw, 0) * new Vector3(0, 0, t.model.spec.rear / 2);
                Game.I.rig.ShowFrom(RealBeltBench.Stage + mid, 4, 0, 20);
                w.Enter();
                Vector3 to = mid - w.At;
                w.Turn(new Vector2(Mathf.DeltaAngle(w.Yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg), 0));
                b.Tick(0.04f);
                if (w.Beside != n) { fail($"a pé: ao lado da {t.model.spec.name} propõe {w.Beside}"); continue; }
                if (n == 0) yield return Shot("pe-empilhadora");
                w.Ride();
                b.Tick(0.04f);
                if (!d.Seated || d.Chosen != n || yard.person != null) fail($"a pé: não entrou na {t.model.spec.name}");
                d.Leave();
                b.Tick(0.04f);
                if (!w.On || w.Riding || d.Seated || w.Blocked(w.At) || (w.At - t.at).magnitude > 4) fail($"a pé: ao sair da {t.model.spec.name} não ficou a pé ao lado, está em {w.At}");
                t.SetAuto(true);
            }
            w.Leave();
            Game.I.rig.ShowFrom(RealBeltBench.Stage + new Vector3(14, 0, -3), 6, 20, 10);
            w.Enter();
            b.Tick(0.04f);
            yield return Shot("pe-estantes");
            w.Leave();
        }

        /// <summary>Está encostado a uma empilhadora que chegou a ele.</summary>
        static bool Touched(ForkliftYard yard, Vector3 p)
        {
            foreach (var t in yard.trucks) if ((t.at - p).magnitude < 4) return true;
            return (p - new Vector3(-6, 0, 3.5f)).magnitude < 5;
        }
    }
}
