using System.Collections;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Ancient Tower ga chiqish yo'li:
    ///  - Yerda: sehrli nur ustuni (Beam Pad) — E bilan teleport yuqoriga.
    ///  - Minora ustida: qattiq platforma + tushish portali — E bilan yerga qaytish.
    /// </summary>
    public sealed class AncientTowerAccess : MonoBehaviour
    {
        // Yerda turuvchi portal
        private sealed class GroundBeam : MonoBehaviour, IInteractable
        {
            public Transform LandingPlatform;
            private bool _busy;

            public string GetPrompt(IInteractor i) => "[E] Ascend to the Ancient Tower";

            public void Interact(IInteractor i)
            {
                if (_busy) return;
                var pc = (i as Component)?.GetComponent<PlayerCharacter>();
                if (pc == null || LandingPlatform == null) return;
                StartCoroutine(Ascend(pc));
            }

            private IEnumerator Ascend(PlayerCharacter pc)
            {
                _busy = true;
                GameEvents.Notify("Ascending…", new Color(0.5f, 0.8f, 1f));
                AudioService.Play("portal_enter", transform.position, 0.8f, 0.8f);

                // Kamera blackout effekti
                VfxSystem.Burst(pc.transform.position + Vector3.up, new Color(0.5f, 0.8f, 1f), 40, 5f, 0.15f);
                yield return new WaitForSeconds(1.2f);

                // Platformaga teleport
                Vector3 dest = LandingPlatform.position + Vector3.up * 1.5f;
                pc.Controller.Teleport(dest);
                VfxSystem.Burst(dest + Vector3.up, new Color(0.5f, 0.8f, 1f), 40, 5f, 0.15f);
                AudioService.Play("portal_enter", dest, 0.8f, 1.2f);
                GameEvents.Notify("You reached the Ancient Tower!", new Color(0.6f, 0.9f, 1f));
                AchievementSystem.Track("portal_enter");

                yield return new WaitForSeconds(1f);
                _busy = false;
            }
        }

        // Minora ustidagi tushish portali
        private sealed class TowerReturnPad : MonoBehaviour, IInteractable
        {
            public Vector3 GroundPos;
            private bool _busy;

            public string GetPrompt(IInteractor i) => "[E] Descend to the ground";

            public void Interact(IInteractor i)
            {
                if (_busy) return;
                var pc = (i as Component)?.GetComponent<PlayerCharacter>();
                if (pc == null) return;
                StartCoroutine(Descend(pc));
            }

            private IEnumerator Descend(PlayerCharacter pc)
            {
                _busy = true;
                GameEvents.Notify("Descending…", new Color(0.5f, 0.8f, 1f));
                AudioService.Play("portal_enter", transform.position, 0.8f, 0.6f);
                VfxSystem.Burst(pc.transform.position + Vector3.up, new Color(0.5f, 0.8f, 1f), 40, 5f, 0.15f);
                yield return new WaitForSeconds(1.2f);

                pc.Controller.Teleport(GroundPos + Vector3.up * 0.5f);
                VfxSystem.Burst(GroundPos + Vector3.up * 2f, new Color(0.5f, 0.8f, 1f), 40, 5f, 0.15f);
                AudioService.Play("portal_enter", GroundPos, 0.8f, 1.2f);
                GameEvents.Notify("Returned to the surface.", GameEvents.InfoColor);
                yield return new WaitForSeconds(1f);
                _busy = false;
            }
        }

        // ------------------------------------------------------------------ Yaratish

        /// <summary>TowerTop ma'lum bo'lgach chaqiriladi.</summary>
        public static AncientTowerAccess Create(WorldGenerator world)
        {
            if (SkyLandmarks.TowerTop == null) return null;

            var go = new GameObject("AncientTowerAccess");
            return go.AddComponent<AncientTowerAccess>().Init(world);
        }

        private AncientTowerAccess Init(WorldGenerator world)
        {
            if (SkyLandmarks.TowerTop == null) return this;

            Vector3 top = SkyLandmarks.TowerTop.Value;

            // Minorani yerga proeksiyasi
            float gx = top.x, gz = top.z;
            float gy = Mathf.Max(world.GetHeight(gx, gz), world.SeaLevel) + 0.5f;
            var groundPos = new Vector3(gx, gy, gz);

            // --- Yerda: Beam Pad ---
            var beamGo = new GameObject("TowerBeamPad");
            beamGo.transform.SetParent(transform, false);
            beamGo.transform.position = groundPos;

            // Trigger sohasi (IInteractor uchun)
            var sph = beamGo.AddComponent<SphereCollider>();
            sph.isTrigger = false;
            sph.radius = 1.8f;

            // Ko'rinadigan tayanch tosh
            var base1 = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            base1.name = "BeamBase";
            base1.transform.SetParent(beamGo.transform, false);
            base1.transform.localPosition = Vector3.zero;
            base1.transform.localScale = new Vector3(2f, 0.3f, 2f);
            base1.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Toon(new Color(0.75f, 0.85f, 1f));
            Destroy(base1.GetComponent<Collider>());

            // Nur ustuni (yuqoriga yo'nalgan uzun nur)
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = "LightBeam";
            beam.transform.SetParent(beamGo.transform, false);
            beam.transform.localPosition = new Vector3(0f, 80f, 0f);
            beam.transform.localScale = new Vector3(0.4f, 80f, 0.4f);
            beam.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Toon(new Color(0.4f, 0.7f, 1f), false, new Color(0.35f, 0.75f, 1.4f));
            Destroy(beam.GetComponent<Collider>());

            // Aylanuvchi kristal
            var crystal = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            crystal.name = "Crystal";
            crystal.transform.SetParent(beamGo.transform, false);
            crystal.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            crystal.transform.localScale = new Vector3(0.8f, 1.4f, 0.8f);
            crystal.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Toon(new Color(0.5f, 0.8f, 1f), true, new Color(0.25f, 0.55f, 1f));
            Destroy(crystal.GetComponent<Collider>());
            beamGo.AddComponent<SpinEffect>().Speed = 60f;

            // Particle motes
            VfxSystem.CreateAmbientMotes(beamGo.transform, 2f, new Color(0.5f, 0.8f, 1f, 0.9f));

            // --- Minora ustida: platforma + tushish portali ---
            // Minora yuzasi: TowerTop dan taxminan -150 metr pastda (spireH=150, base 30m yuqori)
            Vector3 islandSurface = top - Vector3.up * 170f;

            var platformGo = new GameObject("TowerLandingPlatform");
            platformGo.transform.SetParent(transform, false);
            platformGo.transform.position = islandSurface;

            // Qattiq platforma (yerga tushganda to'xtash uchun)
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "PlatformFloor";
            floor.transform.SetParent(platformGo.transform, false);
            floor.transform.localPosition = Vector3.zero;
            floor.transform.localScale = new Vector3(30f, 1f, 30f);
            floor.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Toon(new Color(0.78f, 0.8f, 0.9f));
            // Collider qoladi — yerga tushish uchun kerak

            // Markaziy kristal/portal (tushish uchun)
            var returnCrystal = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            returnCrystal.name = "ReturnCrystal";
            returnCrystal.transform.SetParent(platformGo.transform, false);
            returnCrystal.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            returnCrystal.transform.localScale = new Vector3(1.2f, 2f, 1.2f);
            returnCrystal.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Toon(new Color(1f, 0.6f, 0.3f), true, new Color(0.8f, 0.4f, 0.15f));
            Destroy(returnCrystal.GetComponent<Collider>());

            var returnPadSph = platformGo.AddComponent<SphereCollider>();
            returnPadSph.isTrigger = false;
            returnPadSph.radius = 2f;
            returnPadSph.center = new Vector3(0f, 1.5f, 0f);

            VfxSystem.CreateAmbientMotes(platformGo.transform, 5f, new Color(1f, 0.7f, 0.4f, 0.9f));

            // Interactable component'lar
            var groundBeam = beamGo.AddComponent<GroundBeam>();
            var returnPad  = platformGo.AddComponent<TowerReturnPad>();

            groundBeam.LandingPlatform = platformGo.transform;
            returnPad.GroundPos        = groundPos;

            return this;
        }
    }

    /// <summary>Obyektni aylantirish uchun yordamchi component.</summary>
    public sealed class SpinEffect : MonoBehaviour
    {
        public float Speed = 45f;
        private void Update() => transform.Rotate(0f, Speed * Time.deltaTime, 0f);
    }
}
