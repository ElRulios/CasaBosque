using UnityEngine;
using UnityEngine.InputSystem;

// Controlador en primera persona con CharacterController y el Input System nuevo.
// Usa las acciones del proyecto (Assets/InputSystem_Actions, mapa "Player"):
//   Move (WASD / stick izq.), Look (raton / stick der.), Jump (Espacio), Sprint (Shift), Interact (E).
// Esc libera el cursor; un clic lo vuelve a capturar.
[RequireComponent(typeof(CharacterController))]
public class FirstPersonController : MonoBehaviour
{
    [Header("Movimiento")]
    public float walkSpeed = 3.2f;
    public float sprintSpeed = 5.5f;
    public float acceleration = 12f;
    public float jumpHeight = 0.9f;
    public float gravity = -19.6f;

    [Header("Camara")]
    public Transform cameraPivot;
    [Tooltip("Grados por pixel de movimiento del raton.")]
    public float mouseSensitivity = 0.1f;
    [Tooltip("Grados por segundo con el stick derecho.")]
    public float gamepadLookSpeed = 160f;
    public float pitchLimit = 85f;
    [Tooltip("Balanceo de la camara al caminar.")]
    public float headBobAmount = 0.035f;

    InputAction move, look, jump, sprint, interact;
    CharacterController controller;
    Vector3 horizontalVelocity;
    float verticalVelocity, pitch, bobPhase, cameraBaseHeight;

    public Interactable Focused { get; private set; }
    public bool CursorLocked { get { return Cursor.lockState == CursorLockMode.Locked; } }

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        if (cameraPivot == null) cameraPivot = GetComponentInChildren<Camera>().transform;
        cameraBaseHeight = cameraPivot.localPosition.y;

        InputActionAsset actions = InputSystem.actions;   // acciones de todo el proyecto (Project Settings > Input System)
        move = actions.FindAction("Player/Move", true);
        look = actions.FindAction("Player/Look", true);
        jump = actions.FindAction("Player/Jump", true);
        sprint = actions.FindAction("Player/Sprint", true);
        interact = actions.FindAction("Player/Interact", true);
    }

    void OnEnable()
    {
        InputSystem.actions.FindActionMap("Player", true).Enable();
        SetCursorLocked(true);
    }

    void OnDisable() { SetCursorLocked(false); }

    void Update()
    {
        HandleCursor();
        if (CursorLocked) Look();
        Move();
        Focused = Interactable.Best(cameraPivot, controller);
        if (CursorLocked && Focused != null && interact.WasPressedThisFrame()) Focused.Interact(transform);
    }

    void HandleCursor()
    {
        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) SetCursorLocked(false);
        else if (!CursorLocked && mouse != null && mouse.leftButton.wasPressedThisFrame) SetCursorLocked(true);
    }

    static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    void Look()
    {
        Vector2 delta = look.ReadValue<Vector2>();
        bool pointer = look.activeControl != null && look.activeControl.device is Pointer;
        delta *= pointer ? mouseSensitivity : gamepadLookSpeed * Time.deltaTime;

        transform.Rotate(0f, delta.x, 0f, Space.World);
        pitch = Mathf.Clamp(pitch - delta.y, -pitchLimit, pitchLimit);
        cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    void Move()
    {
        Vector2 input = CursorLocked ? Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f) : Vector2.zero;
        float speed = sprint.IsPressed() ? sprintSpeed : walkSpeed;
        Vector3 wish = (transform.right * input.x + transform.forward * input.y) * speed;
        horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, wish, acceleration * speed * Time.deltaTime);

        if (controller.isGrounded)
        {
            verticalVelocity = -2f;   // pegado al suelo para bajar escalones sin "saltitos"
            if (CursorLocked && jump.WasPressedThisFrame()) verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }
        verticalVelocity += gravity * Time.deltaTime;

        CollisionFlags flags = controller.Move((horizontalVelocity + Vector3.up * verticalVelocity) * Time.deltaTime);
        if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f) verticalVelocity = 0f;

        // balanceo de cabeza proporcional a la velocidad
        float planar = new Vector3(controller.velocity.x, 0f, controller.velocity.z).magnitude;
        if (controller.isGrounded && planar > 0.2f) bobPhase += planar * Time.deltaTime * 2.2f;
        Vector3 lp = cameraPivot.localPosition;
        float target = cameraBaseHeight + Mathf.Sin(bobPhase * Mathf.PI) * headBobAmount * Mathf.Clamp01(planar / walkSpeed);
        lp.y = Mathf.Lerp(lp.y, target, 1f - Mathf.Exp(-15f * Time.deltaTime));
        cameraPivot.localPosition = lp;
    }
}
