using UnityEngine;

/// <summary>
/// The dust cloud a door turns into when it unlocks, and the dust that gathers back into a door
/// when it locks again. Lives on a prefab at Assets/Resources/VFX/DoorPoof.prefab, so doors find
/// it on their own and no room prefab needs wiring. Tune the look on that prefab.
///
/// Gameplay code calls the static helpers, e.g. <c>DoorPoofEffect.PlayPoof(bounds);</c>. Each call
/// spawns a copy of the prefab, builds a one-shot particle system on it, and the copy destroys
/// itself when its particles are gone
/// </summary>
public class DoorPoofEffect : MonoBehaviour
{
    private const string ResourcePath = "VFX/DoorPoof";

    [Header("Look")]
    [Tooltip("A transparent URP particle material. A soft round texture is put on a copy of it at runtime")]
    [SerializeField] private Material particleMaterial;
    [SerializeField] private Color dustColor = new Color(0.78f, 0.74f, 0.68f, 0.85f);

    [Header("Poof (door unlocks)")]
    [SerializeField, Min(1)] private int poofCount = 45;
    [Tooltip("Random lifetime range, in seconds")]
    [SerializeField] private Vector2 poofLifetime = new Vector2(0.5f, 1.1f);
    [Tooltip("Random starting speed range. Particles fly out in random directions")]
    [SerializeField] private Vector2 poofSpeed = new Vector2(1.5f, 4f);
    [Tooltip("Random starting size range. Each particle grows a little as it fades")]
    [SerializeField] private Vector2 poofSize = new Vector2(0.5f, 1.1f);
    [Tooltip("How quickly the dust slows down after bursting out")]
    [SerializeField, Min(0f)] private float poofDrag = 3f;
    [Tooltip("How strongly the dust drifts upward. 0 means no drift")]
    [SerializeField] private float poofRise = 0.25f;

    [Header("Gather (door locks again)")]
    [SerializeField, Min(1)] private int gatherCount = 35;
    [Tooltip("Seconds the dust takes to gather. The door reappears when this ends")]
    [SerializeField, Min(0.05f)] private float gatherDuration = 0.35f;
    [Tooltip("How far outside the door the dust starts, as a multiple of the door's size")]
    [SerializeField, Min(1f)] private float gatherSpread = 1.4f;
    [Tooltip("Random starting size range. Each particle shrinks to nothing as the door appears")]
    [SerializeField] private Vector2 gatherSize = new Vector2(0.5f, 1f);
    [Tooltip("How fast the dust is pulled in toward the door's center")]
    [SerializeField, Min(0f)] private float gatherPull = 1.5f;

    private static DoorPoofEffect prefab;
    private static bool triedLoading;
    private static Material runtimeMaterial;

    // ------------------------------------- Static helpers --------------------------------------//

    /// <summary>
    /// Bursts dust out of the space a door filled. Call it right as the door disappears
    /// </summary>
    /// <param name="doorBounds">The door's world-space bounds</param>
    public static void PlayPoof(Bounds doorBounds)
    {
        DoorPoofEffect effect = Spawn(doorBounds);
        if (effect != null)
        {
            effect.Poof(doorBounds);
        }
    }

    /// <summary>
    /// Gathers dust into the space a door fills. Show the door once the returned time has passed
    /// </summary>
    /// <param name="doorBounds">The door's world-space bounds</param>
    /// <returns>
    /// (float) seconds until the dust has gathered, or 0 if the effect could not be spawned
    /// </returns>
    public static float PlayGather(Bounds doorBounds)
    {
        DoorPoofEffect effect = Spawn(doorBounds);
        if (effect == null)
        {
            return 0f;
        }

        effect.Gather(doorBounds);
        return effect.gatherDuration;
    }

    /// <summary>
    /// Loads the prefab once and spawns a copy of it at the center of the door
    /// </summary>
    /// <param name="doorBounds">The door's world-space bounds</param>
    /// <returns>
    /// (DoorPoofEffect) the new copy, or null if the prefab is missing
    /// </returns>
    private static DoorPoofEffect Spawn(Bounds doorBounds)
    {
        if (prefab == null && !triedLoading)
        {
            triedLoading = true;
            prefab = Resources.Load<DoorPoofEffect>(ResourcePath);
            if (prefab == null)
            {
                Debug.LogWarning($"[DoorPoofEffect] No prefab at Resources/{ResourcePath}. Doors will open and close with no effect.");
            }
        }

        if (prefab == null)
        {
            return null;
        }

        return Instantiate(prefab, doorBounds.center, Quaternion.identity);
    }

    // ------------------------------------- Effects ---------------------------------------------//

    /// <summary>
    /// Builds and plays the outward burst
    /// </summary>
    /// <param name="doorBounds">The door's world-space bounds</param>
    private void Poof(Bounds doorBounds)
    {
        ParticleSystem system = CreateSystem(doorBounds.size, poofCount, poofLifetime.y);

        ParticleSystem.MainModule main = system.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(poofLifetime.x, poofLifetime.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(poofSpeed.x, poofSpeed.y);
        main.startSize = new ParticleSystem.MinMaxCurve(poofSize.x, poofSize.y);
        main.gravityModifier = -poofRise;

        // Slow down after the burst so the cloud hangs in the doorway instead of flying away
        ParticleSystem.LimitVelocityOverLifetimeModule limit = system.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = 100f;
        limit.drag = poofDrag;

        // Grow a little while fading out
        SetSizeOverLifetime(system, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 1.3f)));
        SetAlphaOverLifetime(system, new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0f, 1f));

        system.Play();
    }

    /// <summary>
    /// Builds and plays the inward gather. The dust fades in around the door, is pulled inward,
    /// and shrinks to nothing right as the door reappears
    /// </summary>
    /// <param name="doorBounds">The door's world-space bounds</param>
    private void Gather(Bounds doorBounds)
    {
        ParticleSystem system = CreateSystem(doorBounds.size * gatherSpread, gatherCount, gatherDuration);

        ParticleSystem.MainModule main = system.main;
        main.startLifetime = gatherDuration;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(gatherSize.x, gatherSize.y);

        ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.radial = -gatherPull;

        SetSizeOverLifetime(system, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));
        SetAlphaOverLifetime(system, new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.35f), new GradientAlphaKey(1f, 1f));

        system.Play();
    }

    /// <summary>
    /// Adds a one-shot particle system that fires every particle at once from a box, flies them in
    /// random directions, and destroys this object when they are gone
    /// </summary>
    /// <param name="boxSize">World size of the box to emit from</param>
    /// <param name="count">How many particles to fire</param>
    /// <param name="duration">How long the system runs</param>
    /// <returns>
    /// (ParticleSystem) the new, stopped system, ready to be tuned and played
    /// </returns>
    private ParticleSystem CreateSystem(Vector3 boxSize, int count, float duration)
    {
        ParticleSystem system = gameObject.AddComponent<ParticleSystem>();

        // A new system starts playing at once, and its duration can only be set while stopped
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = system.main;
        main.duration = duration;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;
        main.startColor = dustColor;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.maxParticles = count;

        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = boxSize;
        shape.randomDirectionAmount = 1f;

        ParticleSystemRenderer particleRenderer = GetComponent<ParticleSystemRenderer>();
        particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        particleRenderer.sharedMaterial = GetMaterial();

        return system;
    }

    /// <summary>
    /// Scales each particle's size over its life by a curve
    /// </summary>
    /// <param name="system">The system to change</param>
    /// <param name="curve">Size multiplier from birth (0) to death (1)</param>
    private static void SetSizeOverLifetime(ParticleSystem system, AnimationCurve curve)
    {
        ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, curve);
    }

    /// <summary>
    /// Fades each particle over its life. Color stays white so startColor shows through
    /// </summary>
    /// <param name="system">The system to change</param>
    /// <param name="alphaKeys">Alpha from birth (0) to death (1)</param>
    private static void SetAlphaOverLifetime(ParticleSystem system, params GradientAlphaKey[] alphaKeys)
    {
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            alphaKeys);

        ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
        color.enabled = true;
        color.color = gradient;
    }

    /// <summary>
    /// Makes one shared copy of the particle material with a soft round texture on it, so particles
    /// are puffs instead of squares. Every effect reuses the same copy
    /// </summary>
    /// <returns>
    /// (Material) the shared material
    /// </returns>
    private Material GetMaterial()
    {
        if (runtimeMaterial != null)
        {
            return runtimeMaterial;
        }

        if (particleMaterial != null)
        {
            runtimeMaterial = new Material(particleMaterial);
        }
        else
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
            {
                Debug.LogWarning("[DoorPoofEffect] No particle material set and the URP particle shader was not found.", this);
                return null;
            }
            runtimeMaterial = new Material(shader);
        }

        runtimeMaterial.name = "DoorPoof (runtime)";
        runtimeMaterial.SetTexture("_BaseMap", CreateSoftDot(64));
        return runtimeMaterial;
    }

    /// <summary>
    /// Draws a white circle that fades out softly toward its edge
    /// </summary>
    /// <param name="size">Width and height in pixels</param>
    /// <returns>
    /// (Texture2D) the new texture
    /// </returns>
    private static Texture2D CreateSoftDot(int size)
    {
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.name = "DoorPoofDot (runtime)";

        Color32[] pixels = new Color32[size * size];
        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Mathf.Sqrt((x - half) * (x - half) + (y - half) * (y - half)) / half;
                float alpha = 1f - Mathf.SmoothStep(0f, 1f, distance);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }
}
