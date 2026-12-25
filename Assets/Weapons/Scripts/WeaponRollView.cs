using UnityEngine;
using UnityEngine.UI;

// Created by the chest so existing chest prefabs need no extra UI references.
public sealed class WeaponRollView : MonoBehaviour
{
    private const int RewardIndex = 29;
    private const float Spacing = 108f;
    private RectTransform strip;
    private Image selectedCard;
    private float closeRemaining = -1f;

    public static WeaponRollView Create(Transform chest, WeaponLootTable table, WeaponData reward)
    {
        var root = new GameObject("WeaponRoll", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        root.transform.SetParent(chest, false);
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        var view = root.AddComponent<WeaponRollView>();
        RectTransform viewport = Rect("Viewport", root.transform, new Vector2(756f, 144f));
        Paint(viewport, new Color(0.035f, 0.045f, 0.075f, 0.96f));
        viewport.gameObject.AddComponent<RectMask2D>();
        view.strip = Rect("Strip", viewport, Vector2.zero);
        for (int i = 0; i < RewardIndex + 5; i++)
        {
            WeaponData data = reward;
            if (i != RewardIndex && table.TryRoll(out WeaponData filler)) data = filler;
            RectTransform card = Rect(i == RewardIndex ? "SelectedReward" : "Weapon", view.strip, new Vector2(96f, 112f));
            card.anchoredPosition = new Vector2(i * Spacing, 0f);
            Image background = Paint(card, new Color(0.10f, 0.12f, 0.18f));
            Color rarity = RarityColor(data.Rarity);
            RectTransform accent = Rect("Rarity", card, new Vector2(96f, 4f));
            accent.anchoredPosition = new Vector2(0f, -54f);
            Paint(accent, rarity);
            RectTransform icon = Rect("Icon", card, new Vector2(72f, 72f));
            Image image = Paint(icon, Color.white);
            image.sprite = data.Icon;
            if (image.sprite == null && data.WeaponPrefab.TryGetComponent(out SpriteRenderer renderer))
                image.sprite = renderer.sprite;
            image.preserveAspect = true;
            image.enabled = image.sprite != null;
            if (i == RewardIndex) view.selectedCard = background;
        }
        RectTransform marker = Rect("CenterMarker", root.transform, new Vector2(3f, 148f));
        Paint(marker, new Color(1f, 0.83f, 0.32f));
        view.SetProgress(0f);
        return view;
    }

    public void SetProgress(float progress)
    {
        // Cubic ease-out always moves left and reaches zero velocity at the reward.
        float remaining = 1f - Mathf.Clamp01(progress);
        float eased = 1f - remaining * remaining * remaining;
        strip.anchoredPosition = new Vector2(-Mathf.Lerp(3f * Spacing, RewardIndex * Spacing, eased), 0f);
    }

    public void Finish()
    {
        SetProgress(1f);
        selectedCard.color = new Color(0.38f, 0.29f, 0.08f);
        var outline = selectedCard.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(1f, 0.83f, 0.32f);
        outline.effectDistance = new Vector2(3f, 3f);
        closeRemaining = 1.1f;
    }

    private void Update()
    {
        if (closeRemaining < 0f) return;
        closeRemaining -= Time.unscaledDeltaTime;
        if (closeRemaining <= 0f) Destroy(gameObject);
    }

    private static RectTransform Rect(string name, Transform parent, Vector2 size)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        return rect;
    }

    private static Image Paint(RectTransform rect, Color color)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static Color RarityColor(WeaponRarity rarity)
    {
        switch (rarity)
        {
            case WeaponRarity.Rare: return new Color(0.25f, 0.55f, 1f);
            case WeaponRarity.Epic: return new Color(0.7f, 0.3f, 1f);
            case WeaponRarity.Legendary: return new Color(1f, 0.7f, 0.15f);
            default: return new Color(0.65f, 0.72f, 0.78f);
        }
    }
}
