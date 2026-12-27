using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>Aproximar mais, na fábrica e na Oficina (-parte zoom).</summary>
        IEnumerator ZoomClicks()
        {
            var g = Game.I;
            var cam = g.rig.cam;
            IEnumerator Wheel(int clicks)
            {
                for (int i = 0; i < Mathf.Abs(clicks); i++)
                {
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = at, scroll = new Vector2(0, clicks > 0 ? 120 : -120) });
                    yield return null;
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
                    yield return null;
                }
                yield return Wait(0.7f);
            }
            var m = g.grid.entities.OfType<Machine>().First();
            var spot = m.Core.root.transform.position;
            spot.y = BeltPath.Top;
            g.rig.LookAt(new Vector3(spot.x - 1.5f, 0, spot.z + 1), 14, -10, 47);
            yield return Wait(0.8f);
            yield return MoveTo(cam.WorldToScreenPoint(spot));
            yield return Wheel(4);
            Check(g.rig.Factory.dist > 7, $"de longe é como era ({g.rig.Factory.dist:0.0} m)");
            yield return Wheel(2);
            var aim = cam.WorldToScreenPoint(spot);
            yield return MoveTo(aim);
            yield return Wheel(20);
            float off = ((Vector2)cam.WorldToScreenPoint(spot) - at).magnitude;
            Check(Mathf.Abs(g.rig.Factory.dist - CameraRig.Closest) < 0.01f, $"a roda aproxima até {g.rig.Factory.dist:0.0} m (antes 7)");
            Check(off < 60, $"e o que está debaixo do rato fica lá ({off:0} píxeis)");
            Check(cam.transform.position.y > 1, $"sem ir para debaixo do chão ({cam.transform.position.y:0.0} m)");
            Shot("zoom_fabrica");
            yield return Wait(0.2f);
            yield return Wheel(-40);
            Check(g.rig.Factory.dist > 40, $"e afasta-se tudo outra vez ({g.rig.Factory.dist:0} m)");
            g.OpenWorkshop(m.bp);
            yield return Wait(0.8f);
            yield return MoveTo(new Vector2(Screen.width * 0.5f, Screen.height * 0.45f));
            yield return Wheel(20);
            float near = (cam.transform.position - Workshop.Stage).magnitude;
            Check(near < 2.6f, $"na Oficina também se vê de mais perto ({near:0.0} m)");
            Shot("zoom_oficina");
            yield return Wait(0.2f);
        }
    }
}
