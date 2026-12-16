using UnityEngine;
using UnityEngine.InputSystem;

// Controlador en primera persona con CharacterController y el Input System nuevo.
// Usa las acciones del proyecto (Assets/InputSystem_Actions, mapa "Player"):
//   Move (WASD / stick izq.), Look (raton / stick der.), Jump (Espacio), Sprint (Shift), Interact (E).
// Esc abre/cierra el menu de pausa (ajustes de camara). Mientras hay una vista modal abierta
// (inspeccionar un objeto, leer una nota) el jugador no se mueve y E/Esc la cierran.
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
    [Tooltip("Grados por segundo con el stick derecho a fondo (con la sensibilidad por defecto).")]
    public float gamepadLookSpeed = 220f;
    [Tooltip("Curva del stick: >1 da mas precision cerca del centro.")]
    public float gamepadCurve = 1.6f;
    public float pitchLimit = 85f;
    [Tooltip("Balanceo de la camara al caminar.")]
    public float headBobAmount = 0.035f;

    public static FirstPersonController Instance { get; private set; }

    InputAction move, look, jump, sprint, interact;
    CharacterController controller;
    Camera cam;
    Vector3 horizontalVelocity;
    Vector2 smoothedLook;
    float verticalVelocity, pitch, bobPhase, cameraBaseHeight;
    int modalOpenedFrame = -1;

    public Interactable Focused { get; private set; }
    public bool Paused { get; private set; }
    public IModalView Modal { get; private set; }
    public bool CursorLocked { get { return Cursor.lockState == CursorLockMode.Locked; } }
    public float Speed { get { return new Vector3(controller.velocity.x, 0f, controller.velocity.z).magnitude; } }
    public bool Grounded { get { return controller.isGrounded; } }
    public Transform View { get { return cameraPivot; } }

    void Awake()
    {
        Instance = this;
        GameSettings.Load();
        controller = GetComponent<CharacterController>();
        cam = GetComponentInChildren<Camera>();
        if (cameraPivot == null) cameraPivot = cam.transform;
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

    void OnDisable()
    {
        SetCursorLocked(false);
        Time.timeScale = 1f;
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        bool esc = kb != null && kb.escapeKey.wasPressedThisFrame;

        if (Paused)
        {
            if (esc) SetPaused(false);
            return;
        }
        // en el editor, al hacer clic en la vista Game se vuelve a capturar el cursor
        if (!CursorLocked && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) SetCursorLocked(true);

        if (cam != null && !Mathf.Approximately(cam.fieldOfView, GameSettings.Fov)) cam.fieldOfView = GameSettings.Fov;

        if (Modal != null)
        {
            Modal.ModalLook(ReadLook());
            bool close = esc || (interact.WasPressedThisFrame() && Time.frameCount > modalOpenedFrame);
            if (close) CloseModal();
            Move(Vector2.zero);
            return;
        }
        if (esc) { SetPaused(true); return; }

        Look(ReadLook());
        Move(Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f));
        Focused = Interactable.Best(cameraPivot, controller);
        if (Focused != null && interact.WasPressedThisFrame()) Focused.Interact(transform);
    }

    // ---------------------------------------------------------------- pausa y vistas modales
    public void SetPaused(bool paused)
    {
        Paused = paused;
        Time.timeScale = paused ? 0f : 1f;
        AudioListener.pause = paused;
        SetCursorLocked(!paused);
        if (!paused) GameSettings.Save();
    }

    public void OpenModal(IModalView view)
    {
        Modal = view;
        modalOpenedFrame = Time.frameCount;   // la misma E que lo abrio no debe cerrarlo
        Focused = null;
    }

    public void CloseModal()
    {
        IModalView m = Modal;
        Modal = null;
        if (m != null) m.Close();
    }

    static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    // ---------------------------------------------------------------- camara
    // Grados de giro de este frame segun el dispositivo: raton en grados por pixel,
    // stick en grados por segundo con curva de respuesta. Suavizado opcional (independiente de los FPS).
    Vector2 ReadLook()
    {
        Vector2 raw = look.ReadValue<Vector2>();
        bool pointer = look.activeControl != null && look.activeControl.device is Pointer;
        Vector2 deg;
        if (pointer) deg = raw * GameSettings.Sensitivity;
        else
        {
            float m = raw.magnitude;
            Vector2 curved = m > 0.001f ? raw / m * Mathf.Pow(Mathf.Clamp01(m), gamepadCurve) : Vector2.zero;
            deg = curved * gamepadLookSpeed * (GameSettings.Sensitivity / GameSettings.DefaultSensitivity) * Time.unscaledDeltaTime;
        }
        if (GameSettings.InvertY) deg.y = -deg.y;
        if (GameSettings.Smoothing > 0.01f)
        {
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * Mathf.Lerp(60f, 8f, GameSettings.Smoothing));
            smoothedLook = Vector2.Lerp(smoothedLook, deg / Mathf.Max(Time.unscaledDeltaTime, 1e-4f), k);
            deg = smoothedLook * Time.unscaledDeltaTime;
        }
        return deg;
    }

    void Look(Vector2 deg)
    {
        transform.Rotate(0f, deg.x, 0f, Space.World);
        pitch = Mathf.Clamp(pitch - deg.y, -pitchLimit, pitchLimit);
        cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    // ---------------------------------------------------------------- movimiento
    void Move(Vector2 input)
    {
        float speed = sprint.IsPressed() ? sprintSpeed : walkSpeed;
        Vector3 wish = (transform.right * input.x + transform.forward * input.y) * speed;
        horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, wish, acceleration * speed * Time.deltaTime);

        if (controller.isGrounded)
        {
            verticalVelocity = -2f;   // pegado al suelo para bajar escalones sin "saltitos"
            if (Modal == null && jump.WasPressedThisFrame()) verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }
        verticalVelocity += gravity * Time.deltaTime;

        CollisionFlags flags = controller.Move((horizontalVelocity + Vector3.up * verticalVelocity) * Time.deltaTime);
        if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f) verticalVelocity = 0f;

        // balanceo de cabeza proporcional a la velocidad
        float planar = Speed;
        if (controller.isGrounded && planar > 0.2f) bobPhase += planar * Time.deltaTime * 1.0f;   // ~3 pasos/s caminando
        Vector3 lp = cameraPivot.localPosition;
        float target = cameraBaseHeight + Mathf.Sin(bobPhase * Mathf.PI) * headBobAmount * Mathf.Clamp01(planar / walkSpeed);
        lp.y = Mathf.Lerp(lp.y, target, 1f - Mathf.Exp(-15f * Time.deltaTime));
        cameraPivot.localPosition = lp;
    }

    // paso del balanceo (0..1 por paso), lo usa el sonido de pisadas
    public float StepPhase { get { return bobPhase; } }
}
