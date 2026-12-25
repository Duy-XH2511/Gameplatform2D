using UnityEngine;
using UnityEngine.InputSystem;

namespace Gameplatform2D.WizardPreview
{
    [RequireComponent(typeof(Animator), typeof(SpriteRenderer))]
    public sealed class WizardAnimationPreview : MonoBehaviour
    {
        private static readonly int IsRunning = Animator.StringToHash("IsRunning");
        private static readonly int Jump = Animator.StringToHash("Base Layer.Jump");
        private static readonly int Fall = Animator.StringToHash("Base Layer.Fall");
        private static readonly int Land = Animator.StringToHash("Base Layer.Land");
        private static readonly int Dash = Animator.StringToHash("Base Layer.Dash");
        private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
        private static readonly int Run = Animator.StringToHash("Base Layer.Run");
        private const float MoveSpeed = 2.5f;
        private const float JumpSpeed = 5.5f;
        private const float Gravity = 14f;
        private const float DashSpeed = 15f;
        private const float DashTravelTime = 6f / 30f;
        private const float DashClipTime = 7f / 30f;
        private Animator animator;
        private SpriteRenderer spriteRenderer;
        private Camera sceneCamera;
        private float verticalSpeed;
        private bool airborne;
        private bool landing;
        private bool dashing;
        private float dashElapsed;
        private int dashDirection;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            spriteRenderer = GetComponent<SpriteRenderer>();
            sceneCamera = Camera.main;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            var direction = 0;
            if (keyboard != null)
            {
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) direction--;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) direction++;
            }

            animator.SetBool(IsRunning, direction != 0);
            var position = transform.position;
            if (dashing)
            {
                var nextElapsed = dashElapsed + Time.deltaTime;
                var travelTime = Mathf.Min(nextElapsed, DashTravelTime) - Mathf.Min(dashElapsed, DashTravelTime);
                if (travelTime > 0f)
                {
                    position.x = MoveHorizontally(position.x, dashDirection * DashSpeed * travelTime);
                    transform.position = position;
                }
                dashElapsed = nextElapsed;
                if (dashElapsed >= DashClipTime)
                {
                    dashing = false;
                    animator.Play(airborne ? Fall : direction == 0 ? Idle : Run, 0, 0f);
                }
                return;
            }

            if (keyboard != null && (keyboard.leftShiftKey.wasPressedThisFrame || keyboard.rightShiftKey.wasPressedThisFrame))
            {
                dashDirection = direction != 0 ? direction : spriteRenderer.flipX ? -1 : 1;
                spriteRenderer.flipX = dashDirection < 0;
                dashElapsed = 0f;
                verticalSpeed = 0f;
                landing = false;
                dashing = true;
                animator.Play(Dash, 0, 0f);
                return;
            }

            if (direction != 0)
            {
                spriteRenderer.flipX = direction < 0;
                position.x = MoveHorizontally(position.x, direction * MoveSpeed * Time.deltaTime);
            }

            if (!airborne && keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
            {
                airborne = true;
                landing = false;
                verticalSpeed = JumpSpeed;
                animator.Play(Jump, 0, 0f);
            }

            if (airborne)
            {
                var previousSpeed = verticalSpeed;
                verticalSpeed -= Gravity * Time.deltaTime;
                position.y += (previousSpeed + verticalSpeed) * 0.5f * Time.deltaTime;
                if (position.y <= 0f)
                {
                    position.y = 0f;
                    airborne = false;
                    landing = true;
                    animator.Play(Land, 0, 0f);
                }
                else if (previousSpeed > 0f && verticalSpeed <= 0f)
                {
                    animator.Play(Fall, 0, 0f);
                }
            }
            else if (landing)
            {
                var state = animator.GetCurrentAnimatorStateInfo(0);
                if (state.fullPathHash == Land && state.normalizedTime >= 1f)
                {
                    landing = false;
                    animator.Play(direction == 0 ? Idle : Run, 0, 0f);
                }
            }

            transform.position = position;
        }

        private float MoveHorizontally(float position, float offset)
        {
            if (sceneCamera == null) return position;

            var travelLimit = Mathf.Max(0f, sceneCamera.orthographicSize * sceneCamera.aspect - 0.9f);
            return Mathf.Clamp(position + offset, -travelLimit, travelLimit);
        }

        private void OnGUI()
        {
            GUI.Label(new Rect(16, 12, 420, 26), "A / D or Left / Right to run   |   Space to jump   |   Shift to dash");
        }
    }
}
