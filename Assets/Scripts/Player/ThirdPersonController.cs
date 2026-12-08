using System;
using UnityEngine;
using System.Collections;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// This class acts as the primary controller for third person POV.
/// Here we set fields like movement speed, look sensitivity, and check for ground collisions.
/// </summary>
public class ThirdPersonController : MonoBehaviour
{
    [Header("Stats")]
    [SerializeField] private StatHandler stathandler;
    [SerializeField] private float moveSpeed = 8f;
    [SerializeField] private float jumpHeight = 6.2f;
    [SerializeField] private float jumpCooldown = .1f;
    [SerializeField] private float fallGravityMultiplier = 2f;
    [SerializeField] private float lowJumpGravityMultiplier = 2.5f;
    [SerializeField] private float dragForce = 3f;
    [SerializeField] private int parryInvincibilityFrames = 15;
    [SerializeField] private float parryCooldown = 3f;

    [Header("Grounded")]
    [SerializeField] private Transform groundCheckPoint;
    [SerializeField] private float groundCheckRadius = 0.2f;
    [SerializeField] private LayerMask groundLayer;

    [Header("Cinemachine")]
    [SerializeField] private Transform cameraTarget;
    [SerializeField] private float topClampAngle = 60f;
    [SerializeField] private float bottomClampAngle = -30f;

    [Header("Wall Handling")]
    [SerializeField] private float wallCheckDistance = 0.1f;
    [SerializeField] private float maxWalkableNormalY = 0.7f; // surfaces steeper than this count as walls

    [Header("Other")]
    [SerializeField] private Rigidbody rb;
    [SerializeField] private float animatorSpeed = 1.0f;
    public Animator playerAnimator;
    [SerializeField] private GameObject parryIcon;

    [Header("Dashing")]
    [SerializeField] private float dashPower = 20;
    [SerializeField] private float dashUpwardPower = 0;
    [SerializeField] private float dashDuration = 0.3f;
    [SerializeField] private float dashCooldown = 0.7f;
    [SerializeField] private float dashSpeedIncrease = 10; // how much the player move speed should increase by during the dash
    [SerializeField] private Transform orientation;
    [SerializeField] private TrailRenderer dashTrail;
    private float originalDamping;
    private bool isDashHeld;
    private bool canDash = true;
    public bool allowAllDirections = true;
    public bool disableGravity = true;
    public bool resetVel = true;

    [Header("Dash UI")]
    [SerializeField] private Image dashCooldownBar;
    [SerializeField] private Color cooldownColor = new Color(0.6f, 0.6f, 0.6f);
    [SerializeField] private Color readyColor = Color.cyan;

    [Header("Audio")]
    [SerializeField] private AudioSource dashAudio;
    [SerializeField] private AudioSource jumpAudio;
    [SerializeField] private AudioSource parryAudio;

    [Header("Sensitivity")]
    [Tooltip("Multiplier on raw mouse delta. Overwritten by the player's setting at runtime.")]
    [SerializeField] private float mouseSensitivity = 2f;
    [Tooltip("Controller look speed in degrees per second at full stick deflection.")]
    [SerializeField] private float controllerSensitivity = 200f;
    [SerializeField] private UnityEngine.InputSystem.PlayerInput playerInput;
    [SerializeField] private float mouseDegreesPerPixel = 0.02f;

    // Movement and Look Vectors //
    private Vector2 move;
    private Vector2 look;

    // Mouse: accumulated between frames, consumed once per frame.
    private Vector2 pendingMouseDelta;
    // Stick: a position sampled each frame.
    private Vector2 stickLook;

    // Camera Variables //
    private float yaw;
    private float pitch;
    private const float lookThreshold = 0.01f;

    // Movement-Related Variables //
    private bool isGrounded = true;
    // seconds spent off the ground; a landing sound only plays after a real fall/jump, not when
    // the ground check flickers on uneven floors
    private float airTime;
    private const float minAirTimeForLandSound = 0.2f;
    private bool canJump = true;
    private bool isJumpHeld;
    private float currentSpeed = 0f;
    private float acceleration = 3f;
    private bool MovementLocked = false;
    private bool gameplayInputEnabled = true;

    // Parry Internal Variables //
    private bool parrying = false;
    private int invincibilityFramesRemaining = 0;
    private bool canParry = true;

    // Event-related Variables //
    // Event for when the dash has just started. The inputs are the position and rotation of the player.
    public static event Action<Vector3, Quaternion> OnDashStarted;
    // Event for when the dash has just ended.
    public static event Action OnDashEnded;

    // Event for when a parry is successful
    public static event Action OnParrySuccess;

    ////////////////////////////////// GENERIC METHODS //////////////////////////////////////

    /// <summary>
    /// Runs on start
    /// </summary>
    private void Start()
    {
        if (stathandler == null)
        {
            stathandler = GetComponent<StatHandler>();
        }

        if (playerInput == null)
        { playerInput = GetComponent<PlayerInput>(); }

        if (rb == null)
        {
            Debug.LogError("No Rigidbody found, disabling ThirdPersonController.");
            enabled = false;
            return;
        }
        originalDamping = rb.linearDamping;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        //ensures dash trail isn't on at scene start
        if (dashTrail != null)
            dashTrail.emitting = false;

        SetDashBar(1f);
    }

    /// <summary>
    /// Runs every frame (before LateUpdate)
    /// </summary>
    private void Update()
    {
        GroundedCheck();
    }

    /// <summary>
    /// Runs every frame (after Update)
    /// </summary>
    private void LateUpdate()
    {
        Look();
    }

    /// <summary>
    /// Runs at a fixed framerate of 50Hz
    /// </summary>
    /// <remarks>
    /// Use for phsyics-related functionality
    /// </remarks>
    private void FixedUpdate()
    {
        Move();
        ApplyJumpGravity();

        if (invincibilityFramesRemaining > 0)
        {
            invincibilityFramesRemaining--;
        }
        else
        {
            if (parryIcon != null)
            {
                parryIcon.SetActive(false);
            }
            parrying = false;
        }
    }

    /// <summary>
    /// Generic method for clamping an angle between a minimum and maximum
    /// </summary>
    /// <param name="angle"></param> the angle you want to clamp
    /// <param name="min"></param> the minimum value you want the angle to clamp to
    /// <param name="max"></param> the maximum value you want the angle to clamp to
    /// <returns></returns> returns the new angle, clamped if outside of the min and max bounds
    private float ClampAngle(float angle, float min, float max)
    {
        float centralAngle = (min + max) / 2;

        if (angle < centralAngle - 360f)
        {
            angle += 360f;
        }

        if (angle > centralAngle + 360f)
        {
            angle -= 360f;
        }

        return Mathf.Clamp(angle, min, max);
    }

    ///////////////////////////////// MOVEMENT-RELATED METHODS /////////////////////////////////////////

    /// <summary>
    /// Checks if the player is on the ground using a Physics raycast of a sphere
    /// </summary>
    private void GroundedCheck()
    {
        bool wasGrounded = isGrounded;
        isGrounded = Physics.CheckSphere(groundCheckPoint.position, groundCheckRadius, groundLayer);

        if (!isGrounded)
        {
            airTime += Time.deltaTime;
        }
        else
        {
            if (!wasGrounded && airTime >= minAirTimeForLandSound)
            {
                AudioManager.Instance?.PlayLand();
            }
            airTime = 0f;
        }

        //PLACEHOLDER - USED FOR ANIMATOR, edge cases with falling so doing it the dumb dumb way
        //playerAnimator.SetBool("isJumping", false);
    }

    /// <summary>
    /// Jumps (called on input) if the player is grounded and not on the jump cooldown by adding a force to the rigidbody
    /// </summary>
    private void Jump()
    {
        if (!canJump || !isGrounded)
        {
            return;
        }

        rb.AddForce(Vector3.up * jumpHeight, ForceMode.Impulse);

        if (jumpAudio != null)
        {
            jumpAudio.Play();
        }

        //PLACEHOLDER - USED FOR ANIMATOR
        //playerAnimator.SetBool("isJumping", true);

        canJump = false;
        StartCoroutine(JumpCooldown());
    }

    /// <summary>
    /// Adds extra gravity to shape the jump arc so that falls are faster than rises,
    /// and releasing jump while rising cuts the jump short.
    /// </summary>
    private void ApplyJumpGravity()
    {
        if (MovementLocked)
        {
            return;
        }

        float verticalSpeed = rb.linearVelocity.y;
        float multiplier = 1f;

        if (verticalSpeed < 0f)
        {
            multiplier = fallGravityMultiplier;
        }
        else if (verticalSpeed > 0f && !isJumpHeld)
        {
            multiplier = lowJumpGravityMultiplier;
        }

        // Rigidbody already applies 1x gravity, so only add the difference
        rb.linearVelocity += Vector3.up * Physics.gravity.y * (multiplier - 1f) * Time.fixedDeltaTime;

        // adds drag to the Y value to make jumping look more natural
        if (!isGrounded)
        {
            Vector3 v = rb.linearVelocity;
            v.y *= 1f - dragForce * Time.fixedDeltaTime;
            rb.linearVelocity = v;
        }
    }

    /// <summary>
    /// The coroutine that runs the duration of the jump cooldown. Waits 0.25s by default, and until grounded if not grounded by that time.
    /// Once grounded, waits the duration of jumpCooldown before allowing the player to jump again
    /// </summary>
    /// <returns>
    /// An <see cref="System.Collections.IEnumerator"/> object that can be used to iterate through the collection.
    /// </returns>
    private IEnumerator JumpCooldown()
    {
        yield return new WaitForSeconds(0.25f);

        var waitForGrounded = new WaitUntil(() => isGrounded);
        yield return waitForGrounded;

        yield return new WaitForSeconds(jumpCooldown);
        canJump = true;
    }

    /// <summary>
    /// Moves the target at an accelerating speed (for smoothness) up to a default maximum.
    /// Movement is by default in the direction of WASD with W always pointing in the direction the player is looking, and ASD relative to that.
    /// </summary>
    private void Move()
    {
        float speedMultiplier = stathandler != null ? stathandler.GetStat(Stat.MovementSpeed) : 1f;
        float targetSpeed = moveSpeed * move.magnitude * speedMultiplier;

        playerAnimator.speed = animatorSpeed;

        // Snap to zero when there's no input, otherwise ease toward the target speed. NECESSARY FOR ANIMATOR TO WORK
        if (move.sqrMagnitude < 0.01f)
        {
            currentSpeed = 0f;
        }
        else
        {
            currentSpeed = Mathf.Lerp(currentSpeed, targetSpeed, Time.fixedDeltaTime * acceleration);
        }

        // Rotate the player body to match the camera's horizontal rotation (mouse X)
        rb.MoveRotation(Quaternion.Euler(0f, yaw, 0f));

        Vector3 forward = cameraTarget.forward;
        Vector3 right = cameraTarget.right;

        forward.y = 0f;
        right.y = 0f;
        forward.Normalize();
        right.Normalize();

        Vector3 moveDirection = (forward * move.y + right * move.x).normalized;
        Vector3 currentVelocity = rb.linearVelocity;

        // While locked, something else (a dash for now) owns horizontal velocity
        if (!MovementLocked)
        {
            if (moveDirection.sqrMagnitude > 0.01f)
            {
                Vector3 horizontalVelocity = moveDirection * currentSpeed;

                // Look ahead for a wall so we don't keep pushing into it
                float checkDistance = wallCheckDistance + horizontalVelocity.magnitude * Time.fixedDeltaTime;

                if (rb.SweepTest(moveDirection, out RaycastHit hit, checkDistance, QueryTriggerInteraction.Ignore)
                    && hit.normal.y < maxWalkableNormalY)
                {
                    // Remove the part of our movement that goes into the wall, keep the part along it
                    Vector3 wallNormal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
                    horizontalVelocity = Vector3.ProjectOnPlane(horizontalVelocity, wallNormal);
                }

                rb.linearVelocity = new Vector3(horizontalVelocity.x, currentVelocity.y, horizontalVelocity.z);
            }
            else
            {
                rb.linearVelocity = new Vector3(0f, currentVelocity.y, 0f);
            }
        }

        //USED FOR ANIMATOR, takes flat velocity ignoring acceleration, used for anim triggers
        // USED FOR ANIMATOR
        Vector3 flatVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        playerAnimator.SetFloat("playerSpeed", flatVelocity.magnitude);

        // Direction relative to the player's facing (-1 to 1). Damped so blends are smooth.
        playerAnimator.SetFloat("moveX", move.x, 0.1f, Time.fixedDeltaTime);
        playerAnimator.SetFloat("moveY", move.y, 0.1f, Time.fixedDeltaTime);
    }

    /// <summary>
    /// Rotates the camera around the player based on the displacement of the mouse's position and the lookSensitivity.
    /// </summary>
    private void Look()
    {
        if (!gameplayInputEnabled)
        {
            // Discard movement made while paused, or it all applies at once on resume.
            pendingMouseDelta = Vector2.zero;
            return;
        }

        yaw += pendingMouseDelta.x * mouseSensitivity * mouseDegreesPerPixel;
        pitch -= pendingMouseDelta.y * mouseSensitivity * mouseDegreesPerPixel;
        pendingMouseDelta = Vector2.zero;

        // Stick is a held position, so it needs delta time. Deadzone belongs here.
        if (stickLook.sqrMagnitude >= lookThreshold)
        {
            yaw += stickLook.x * controllerSensitivity * Time.deltaTime;
            pitch -= stickLook.y * controllerSensitivity * Time.deltaTime;
        }

        yaw = ClampAngle(yaw, float.MinValue, float.MaxValue);
        pitch = ClampAngle(pitch, bottomClampAngle, topClampAngle);

        cameraTarget.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
    }

    //////////////// DASH-RELATED METHODS ////////////////

    /// <summary>
    /// applies velocity to make player dash
    /// </summary>
    private void Dash()
    {
        if (!canDash)
        {
            return;
        }

        OnDashStarted?.Invoke(transform.position, transform.rotation);
        if (dashAudio != null)
        {
            dashAudio.Play();
        }

        rb.linearDamping = 0;

        Transform forwardT;
        forwardT = orientation;

        Vector3 direction = GetDirection(forwardT);

        moveSpeed += dashSpeedIncrease;
        MovementLocked = true;
        Vector3 forceToApply = direction * dashPower + orientation.up * dashUpwardPower;

        //triggers oneshot dash animation & dash trail renderer
        playerAnimator.SetTrigger("dash");

        if (dashTrail != null)
        {
            dashTrail.Clear();        // removes leftover trail from a previous dash
            dashTrail.emitting = true;
        }

        if (disableGravity)
        {
            rb.useGravity = false;
        }

        if (resetVel)
        {
            rb.linearVelocity = Vector3.zero;
        }

        rb.AddForce(forceToApply, ForceMode.Impulse);
        Invoke(nameof(ResetDash), dashDuration);

        canDash = false;
        float cooldown = CurrentDashCooldown();
        StartCoroutine(DashCooldown(cooldown));
        StartCoroutine(AnimateDashBar(cooldown));
    }

    /// <summary>
    /// Updates the dash cooldown bar. 0 = just dashed, 1 = ready to dash again.
    /// </summary>
    private void SetDashBar(float fill)
    {
        if (dashCooldownBar == null)
        {
            return;
        }

        dashCooldownBar.fillAmount = Mathf.Clamp01(fill);
        dashCooldownBar.color = fill >= 1f ? readyColor : cooldownColor;
    }

    /// <summary>
    /// Helper method to stop the dash after set time
    /// </summary>
    private void ResetDash()
    {
        MovementLocked = false;
        moveSpeed -= dashSpeedIncrease;
        rb.linearDamping = originalDamping;

        if (disableGravity)
        {
            rb.useGravity = true;
        }

        //turns dash trail back off
        if (dashTrail != null)
        {
            dashTrail.emitting = false;
        }
        OnDashEnded?.Invoke();
    }

    /// <summary>
    /// The coroutine that runs the duration of the dash cooldown. Waits 0.25s by default, then
    /// waits the duration of dashCooldown before allowing the player to dash again
    /// </summary>
    /// <returns>
    /// An <see cref="System.Collections.IEnumerator"/> object that can be used to iterate through the collection.
    /// </returns>
    private IEnumerator DashCooldown(float cooldown)
    {
        yield return new WaitForSeconds(dashDuration);

        yield return new WaitForSeconds(cooldown);
        canDash = true;
    }

    /// <summary>
    /// The dash cooldown after potions/tarot cards, from the DashCooldown stat (a multiplier on dashCooldown)
    /// </summary>
    /// <returns> Seconds to wait after a dash ends before the player can dash again </returns>
    private float CurrentDashCooldown()
    {
        float multiplier = stathandler != null ? stathandler.GetStat(Stat.DashCooldown) : 1f;
        return dashCooldown * Mathf.Max(0f, multiplier);
    }

    //coroutine that tracks the dash cooldown and applies value to DashbarFill
    private IEnumerator AnimateDashBar(float cooldown)
    {
        float totalTime = dashDuration + cooldown;
        float elapsed = 0f;

        SetDashBar(0f);

        while (elapsed < totalTime)
        {
            elapsed += Time.deltaTime;
            SetDashBar(elapsed / totalTime);
            yield return null;
        }

        SetDashBar(1f);
    }

    /// <summary>
    /// helper method to determine the direction of the dash
    /// </summary>
    /// <param name="forwardT"> Transform being used to extract the direction </param>
    /// <returns> A vector of the direction the player should dash </returns>
    private Vector3 GetDirection(Transform forwardT)
    {
        float horizontalInput = move.x;
        float verticalInput = move.y;
        // flatten the axes first so camera pitch doesn't change the weighting between forward and right
        Vector3 flatForward = Vector3.ProjectOnPlane(forwardT.forward, Vector3.up);
        if (flatForward.sqrMagnitude < 0.0001f)
        {
            // camera looking straight up/down: fall back to the player's own facing
            flatForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        }
        flatForward.Normalize();
        Vector3 flatRight = Vector3.ProjectOnPlane(forwardT.right, Vector3.up).normalized;

        Vector3 direction;
        if (allowAllDirections)
        {
            direction = flatForward * verticalInput + flatRight * horizontalInput;
        }
        else
        {
            direction = flatForward;
        }
        if (move.sqrMagnitude < 0.01f)
        {
            direction = flatForward;
        }
        return direction.normalized;
    }

    ///////////////////////// PARRY-RELATED METHODS /////////////////////////

    /// <summary>
    /// invokes the OnParrySuccess event so that other classes, especially
    /// BaseProjectileBehavior can call this instead
    /// </summary>
    public void NotifyParrySuccess()
    {
        OnParrySuccess?.Invoke();
    }

    /// <summary>
    /// The parry window after potions/tarot cards, from the ParryWindow stat (a multiplier on parryInvincibilityFrames)
    /// </summary>
    /// <returns> Number of physics ticks the parry lasts, at least 1 </returns>
    private int CurrentParryFrames()
    {
        float multiplier = stathandler != null ? stathandler.GetStat(Stat.ParryWindow) : 1f;
        return Mathf.Max(1, Mathf.RoundToInt(parryInvincibilityFrames * multiplier));
    }

    private IEnumerator ParryCooldown()
    {
        yield return new WaitForSeconds(parryCooldown);
        canParry = true;
    }

    public bool ParryActive()
    {
        return parrying;
    }

    ///////////////////////////////// ON METHODS FOR RECOGNIZING UNITY'S INPUT SYSTEM /////////////////////////////////////

    /// <summary>
    /// Retrieves the input from the Move input action in Unity's InputSystem
    /// </summary>
    /// <param name="inputValue"></param> the value of the Move input action (a Vector2)
    private void OnMove(InputValue inputValue)
    {
        if (!gameplayInputEnabled)
            return;

        move = inputValue.Get<Vector2>();
    }

    /// <summary>
    /// Retrieves the input from the Jump input action in Unity's InputSystem
    /// </summary>
    /// <param name="inputValue"></param> the value of the Jump input action (a button press or release)
    private void OnJump(InputValue inputValue)
    {
        if (!gameplayInputEnabled)
            return;

        isJumpHeld = inputValue.isPressed;

        if (inputValue.isPressed)
        {
            Jump();
        }
    }

    /// <summary>
    /// Retrieves the input from the Look input action in Unity's InputSystem
    /// </summary>
    /// <param name="inputValue"></param> the value of the Look input action (a mouse's displacement/delta)
    private void OnLook(InputValue inputValue)
    {
        if (!gameplayInputEnabled)
            return;

        Vector2 value = inputValue.Get<Vector2>();
        bool usingGamepad = playerInput != null && playerInput.currentControlScheme == "Gamepad";

        if (usingGamepad)
        { stickLook = value; }
        else
        { pendingMouseDelta += value; }
    }

    /// <summary>
    /// Retrieves the input from the Dash input action in Unity's InputSystem
    /// </summary>
    /// <param name="inputValue"></param> the value of the Dash input action (a button press or release)
    private void OnDash(InputValue inputValue)
    {
        if (!gameplayInputEnabled)
            return;

        isDashHeld = inputValue.isPressed;

        if (inputValue.isPressed)
        {
            Dash();
        }
    }

    /// <summary>
    /// Retrieves the input from the Parry input action in Unity's InputSystem
    /// </summary>
    /// <param name="inputValue"></param> the value of the Parry input action (a button press or release)
    private void OnParry(InputValue inputValue)
    {
        if (!gameplayInputEnabled)
            return;

        if (inputValue.isPressed && canParry)
        {
            if (parryAudio != null)
            {
                parryAudio.Play();
            }

            if (parryIcon != null)
            {
                parryIcon.SetActive(true);
            }

            invincibilityFramesRemaining = CurrentParryFrames();
            parrying = true;
            canParry = false;
            StartCoroutine(ParryCooldown());
        }
    }

    private void OnEnable()
    {
        SettingsManager.OnSettingsChanged += ApplySettings;
        StateManager.OnStateChanged += HandleStateChanged;

        if (SettingsManager.Instance != null)
        { ApplySettings(SettingsManager.Instance.Current); }
        if (StateManager.Instance != null)
        { HandleStateChanged(StateManager.Instance.GetCurrentState()); }
    }

    private void OnDisable()
    {
        SettingsManager.OnSettingsChanged -= ApplySettings;
        StateManager.OnStateChanged -= HandleStateChanged;

        // A pending Invoke is dropped if this object is destroyed, so a dash cut short here would
        // never end: speed stays boosted and OnDashEnded never fires (Heal on Dash would keep the
        // player immune). Finish the dash now instead.
        if (IsInvoking(nameof(ResetDash)))
        {
            CancelInvoke(nameof(ResetDash));
            ResetDash();
        }
    }

    /// <summary>
    /// Gameplay input only applies while a run is actually running. LateUpdate and Update still
    /// tick at timeScale 0, so pausing alone does not stop mouse look.
    /// </summary>
    private void HandleStateChanged(GameState state)
    {
        gameplayInputEnabled = state == GameState.inPlay || state == GameState.tutorial;

        if (!gameplayInputEnabled)
        {
            // Drop anything in flight so nothing fires or snaps when play resumes.
            move = Vector2.zero;
            pendingMouseDelta = Vector2.zero;
            stickLook = Vector2.zero;
            isJumpHeld = false;
        }
    }

    private void ApplySettings(GameSettings settings)
    {
        mouseSensitivity = settings.mouseSensitivity;
        controllerSensitivity = settings.controllerSensitivity;
    }

    public void OnEscape(InputValue value)
    {
        if (value.isPressed)
        {
            if (SettingsMenu.Instance != null && SettingsMenu.Instance.IsOpen)
            { SettingsMenu.Instance.RequestClose(); }
            else
            { GameManager.Instance.TogglePause(); }
        }
    }
}
