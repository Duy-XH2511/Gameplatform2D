using UnityEngine;

public class SpriteOutlineSync : MonoBehaviour
{
    public SpriteRenderer playerRenderer;
    public SpriteRenderer outlineRenderer;

    void LateUpdate()
    {
        if (playerRenderer == null || outlineRenderer == null)
            return;

        outlineRenderer.sprite = playerRenderer.sprite;
        outlineRenderer.flipX = playerRenderer.flipX;
        outlineRenderer.flipY = playerRenderer.flipY;
    }
}