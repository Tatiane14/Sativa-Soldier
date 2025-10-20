using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("Movimentação")]
    public float walkSpeed = 3.5f;
    public float runSpeed = 6.0f;
    public float turnSpeed = 10f;

    [Header("Gravidade e Pulo")]
    [Tooltip("Mais negativa = cai mais rápido (feeling mais pesado)")]
    public float gravity = -20f;   // como no seu Inspector
    [Tooltip("Altura APROXIMADA do pulo em metros (ex.: 1.5 = ~1,5 m)")]
    public float jumpForce = 1.5f;   // como no seu Inspector

    [Header("Estabilidade (anti-flicker)")]
    [Tooltip("Mantém Jump=true no início do salto p/ garantir a abertura dos braços")]
    public float jumpHoldTime = 0.25f;   // como no seu Inspector
    [Tooltip("Considera queda real quando velY <= isso")]
    public float fallThreshold = -0.15f;  // como no seu Inspector
    [Tooltip("Tempo mínimo tocando o chão até marcar Floor=true")]
    public float groundStickyTime = 0.06f;   // como no seu Inspector

    [Header("Animator (nomes dos estados)")]
    public string jumpStateName = "JumpWhileRunning";
    public string fallStateName = "FallingLoop";

    [Tooltip("Offset de início do clipe de pulo (0..1) — abre o braço cedo")]
    public float jumpStartOffset = 0.14f;   // como no seu Inspector
    [Tooltip("Blend do take-off")]
    public float jumpBlendTime = 0.06f;

    [Tooltip("Offset de início do clipe de queda (0..1) — evita 'flash' no braço")]
    public float fallStartOffset = 0.22f;   // como no seu Inspector
    [Tooltip("Blend ao entrar no Falling")]
    public float fallBlendTime = 0.10f;

    [Header("Opções")]
    public bool useCameraDirection = true;
    public bool debugLogs = false;

    // ---------- Privados ----------
    CharacterController controller;
    Animator animator;
    Transform cam;

    float velY = 0f;
    float jumpHoldTimer = 0f;
    float groundedAccum = 0f;   // acumula tempo tocando o chão
    bool wasGrounded = true; // estado do frame anterior
    float baseStepOffset;
    bool didFallCrossfade = false; // evita re-disparo de queda

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        animator = GetComponent<Animator>();
    }

    void Start()
    {
        cam = Camera.main ? Camera.main.transform : null;

        controller.minMoveDistance = 0f;
        if (controller.skinWidth < 0.06f) controller.skinWidth = 0.06f;
        baseStepOffset = controller.stepOffset;

        groundedAccum = groundStickyTime; // começa grounded
        // No Animator: desmarcar Apply Root Motion
    }

    void Update()
    {
        // -------- INPUT (Keyboard) --------
        float h = 0f, v = 0f;
        bool sprint = false, jumpPressed = false;
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) h -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) h += 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v -= 1f;
            sprint = kb.leftShiftKey.isPressed;
            jumpPressed = kb.spaceKey.wasPressedThisFrame;
        }

        // -------- Direção --------
        Vector3 dir = new Vector3(h, 0f, v);
        if (dir.sqrMagnitude > 1f) dir.Normalize();
        if (useCameraDirection && cam != null)
        {
            dir = cam.TransformDirection(dir);
            dir.y = 0f;
            dir.Normalize();
        }
        float moveSpeed = sprint ? runSpeed : walkSpeed;

        // -------- Física Vertical --------
        if (wasGrounded)
        {
            if (velY < -2f) velY = -2f; // cola no chão

            if (jumpPressed)
            {
                velY = Mathf.Sqrt(jumpForce * -2f * gravity); // altura ≈ jumpForce (m)
                jumpHoldTimer = jumpHoldTime;
                didFallCrossfade = false;

                // Inicia clipe de pulo adiantado para abrir braço cedo
                if (animator && !string.IsNullOrEmpty(jumpStateName))
                {
                    float start = Mathf.Clamp01(jumpStartOffset);
                    if (jumpBlendTime <= 0.001f)
                        animator.Play(jumpStateName, 0, start); // corte
                    else
                        animator.CrossFadeInFixedTime(jumpStateName, jumpBlendTime, 0, start);
                }

                if (debugLogs) Debug.Log($"Jump start @ {jumpStartOffset}");
            }
        }
        else
        {
            velY += gravity * Time.deltaTime;
            if (velY < -50f) velY = -50f; // segurança
            if (jumpHoldTimer > 0f) jumpHoldTimer -= Time.deltaTime;
        }

        // stepOffset só no chão
        controller.stepOffset = wasGrounded ? baseStepOffset : 0f;

        // -------- Mover + Rotacionar --------
        Vector3 horizontal = dir * moveSpeed;
        Vector3 velocity = horizontal + Vector3.up * velY;
        controller.Move(velocity * Time.deltaTime);

        // -------- Grounded (após mover) --------
        bool rawGrounded = (controller.collisionFlags & CollisionFlags.Below) != 0;
        groundedAccum = rawGrounded ? Mathf.Min(groundedAccum + Time.deltaTime, groundStickyTime) : 0f;
        bool isGrounded = groundedAccum >= groundStickyTime;

        if (dir.sqrMagnitude > 0.0001f)
        {
            Quaternion look = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, Time.deltaTime * turnSpeed);
        }

        // -------- Entrada na queda com offset (evita flash no braço) --------
        if (!isGrounded && jumpHoldTimer <= 0f && velY <= fallThreshold && !didFallCrossfade && animator)
        {
            var st = animator.GetCurrentAnimatorStateInfo(0);
            if (st.IsName(jumpStateName)) // só se ainda está no Jump
            {
                animator.CrossFadeInFixedTime(fallStateName, fallBlendTime, 0, Mathf.Clamp01(fallStartOffset));
                didFallCrossfade = true;
                if (debugLogs) Debug.Log($"Fall @ {fallStartOffset}");
            }
        }
        if (isGrounded) didFallCrossfade = false;

        // -------- Animator (bools) --------
        if (animator)
        {
            bool isMovingOnGround = horizontal.sqrMagnitude > 0.01f && isGrounded;

            animator.SetBool("Speed", isMovingOnGround);  // não corre no ar
            animator.SetBool("Floor", isGrounded);

            // Jump = no ar + (fase inicial segurada OU ainda não caiu de verdade)
            bool jumpBool = !isGrounded && (jumpHoldTimer > 0f || velY > fallThreshold);
            animator.SetBool("Jump", jumpBool);
        }

        wasGrounded = isGrounded;

        if (debugLogs)
        {
            Debug.DrawRay(transform.position + Vector3.up * 0.1f,
                          Vector3.down * 0.4f,
                          isGrounded ? Color.green : Color.red);
        }
    }
}
