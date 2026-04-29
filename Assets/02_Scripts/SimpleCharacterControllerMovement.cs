using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(CharacterController))]
public class SimpleCharacterControllerMovement : MonoBehaviour
{
    public float movementSpeed = 3f;
    public float gravity = -9.81f;
    public float groundStickForce = -2f;

    private CharacterController controller;
    private Vector3 verticalVelocity;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
    }

    void Update()
    {
#if ENABLE_INPUT_SYSTEM
        Vector2 input = new Vector2(
            Keyboard.current[Key.A].isPressed ? -1f : Keyboard.current[Key.D].isPressed ? 1f : 0f,
            Keyboard.current[Key.S].isPressed ? -1f : Keyboard.current[Key.W].isPressed ? 1f : 0f
        );
#else
        Vector2 input = new Vector2(
            Input.GetAxisRaw("Horizontal"),
            Input.GetAxisRaw("Vertical")
        );
#endif

        Vector3 move = new Vector3(input.x, 0f, input.y);
        move = Vector3.ClampMagnitude(move, 1f);

        controller.Move(move * movementSpeed * Time.deltaTime);

        if (controller.isGrounded && verticalVelocity.y < 0f)
        {
            verticalVelocity.y = groundStickForce;
        }

        verticalVelocity.y += gravity * Time.deltaTime;
        controller.Move(verticalVelocity * Time.deltaTime);
    }
}