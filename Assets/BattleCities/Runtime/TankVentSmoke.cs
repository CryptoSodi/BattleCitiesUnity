using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BattleCities
{
    /// <summary>Attach to the instantiated tank root. One world-space particle system serves all vents.</summary>
    [DisallowMultipleComponent]
    public sealed class TankVentSmoke : MonoBehaviour
    {
        [SerializeField, Range(0f, 2f)] float density = 1f;
        [SerializeField, Range(0f, 1f)] float lightLevel = 1f;

        sealed class Vent
        {
            public Transform mount;
            public float wait;
            public bool turret, deck, paired;
        }

        readonly List<Vent> vents = new List<Vent>(6);
        readonly System.Random rng = new System.Random();
        ParticleSystem stream;
        Material smokeMaterial;
        Vector3 lastPosition;
        Quaternion lastRotation;
        float load;
        bool controlled;

        public void SetLightLevel(float value) => lightLevel = Mathf.Clamp01(value);

        public void RefreshVents()
        {
            vents.Clear();
            foreach (var node in GetComponentsInChildren<Transform>(true))
            {
                string id = node.name;
                if (!id.StartsWith("VentSmoke", StringComparison.Ordinal)) continue;
                bool deck = id.StartsWith("VentSmokeDeck", StringComparison.Ordinal);
                vents.Add(new Vent {
                    mount = node, wait = Range(0f, .13f), deck = deck,
                    turret = id.StartsWith("VentSmokeTurret", StringComparison.Ordinal),
                    paired = deck || id.StartsWith("VentSmokeRear", StringComparison.Ordinal) && id != "VentSmokeRear"
                });
            }
        }

        float Range(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());

        void Awake()
        {
            var shader = Resources.Load<Shader>("BattleCitiesVentSmoke");
            if (!shader)
            {
                Debug.LogError("TankVentSmoke requires Resources/BattleCitiesVentSmoke.shader", this);
                enabled = false;
                return;
            }

            smokeMaterial = new Material(shader);
            var child = new GameObject("Tank exhaust") { layer = gameObject.layer };
            child.transform.SetParent(transform, false);
            stream = child.AddComponent<ParticleSystem>();
            stream.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = stream.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = 160;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            var emission = stream.emission;
            emission.enabled = false;
            var shape = stream.shape;
            shape.enabled = false;
            var growth = stream.sizeOverLifetime;
            growth.enabled = true;
            growth.size = new ParticleSystem.MinMaxCurve(1f,
                new AnimationCurve(new Keyframe(0f, .23f, 1.8f, 1.8f), new Keyframe(1f, 1f, .42f, .42f)));
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .05f),
                        new GradientAlphaKey(1f, .28f), new GradientAlphaKey(0f, 1f) });
            var fade = stream.colorOverLifetime;
            fade.enabled = true;
            fade.color = gradient;
            var lift = stream.forceOverLifetime;
            lift.enabled = true;
            lift.space = ParticleSystemSimulationSpace.World;
            var renderer = child.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = smokeMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
        }

        void OnEnable()
        {
            if (!stream) return;
            RefreshVents();
            lastPosition = transform.position;
            lastRotation = transform.rotation;
            load = 0f;
            stream.Play();
            if (controlled) stream.Pause(true);
        }

        void OnDisable()
        {
            if (stream) stream.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        void OnDestroy()
        {
            if (stream) Destroy(stream.gameObject);
            if (smokeMaterial) Destroy(smokeMaterial);
        }

        // Gameplay and TV replays provide their presentation delta explicitly,
        // so pausing and replay speed affect exhaust without changing simulation.
        public void Tick(float dt)
        {
            if (!controlled)
            {
                controlled = true;
                if (stream) stream.Pause(true);
            }
            if (!stream || dt <= 0f) return;
            Advance(dt);
            stream.Simulate(dt, false, false, false);
        }

        void LateUpdate() { if (!controlled) Advance(Time.deltaTime); }

        void Advance(float dt)
        {
            if (!stream || dt <= 0f || vents.Count == 0) return;
            float width = Mathf.Max(.001f, Mathf.Abs(transform.lossyScale.x));
            float speed = Vector3.Distance(transform.position, lastPosition) / (width * dt);
            float turn = Quaternion.Angle(transform.rotation, lastRotation) / dt;
            float target = Mathf.Clamp01(Mathf.Max(speed / .4f, turn / 90f));
            load = Mathf.Lerp(load, target, 1f - Mathf.Exp(-5f * dt));
            lastPosition = transform.position;
            lastRotation = transform.rotation;
            smokeMaterial.SetFloat("_LightLevel", lightLevel);
            var lift = stream.forceOverLifetime;
            lift.y = .44f * width;
            if (density <= 0f) return;
            foreach (Vent vent in vents)
            {
                if (!vent.mount || !vent.mount.gameObject.activeInHierarchy) continue;
                vent.wait -= dt;
                if (vent.wait > 0f) continue;
                vent.wait = Mathf.Max(0f, vent.wait + Range(.82f, 1.18f) / ((7.8f + 4f * load) * density));
                float opacity = (.40f + .075f * load) * (vent.paired ? .72f : vent.turret ? .80f : 1f);
                Vector3 drift = vent.mount.forward * (vent.deck ? .095f : .16f)
                    - transform.forward * (vent.deck ? .16f : .08f)
                    + new Vector3(Range(-.04f,.04f), Range(.085f,.145f), Range(-.04f,.04f));
                stream.Emit(new ParticleSystem.EmitParams {
                    position = vent.mount.position, velocity = drift * width,
                    startLifetime = Range(1.08f,1.41f) * (vent.turret ? .82f : 1f),
                    startSize = Range(.24f,.34f) * width * (vent.turret ? .73f : 1f),
                    startColor = new Color(1f,1f,1f,opacity * Range(.82f,1.1f)),
                    rotation = Range(0f,360f), angularVelocity = Range(-60f,60f)
                }, 1);
            }
        }
    }
}
