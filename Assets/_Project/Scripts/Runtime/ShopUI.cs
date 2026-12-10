using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AWWC.Painting
{
    /// <summary>
    /// The Paints &amp; Co. upgrade screen. Lists every upgrade in the player's catalogue, one
    /// ShopRow each. Opened from the shop truck; Esc, E or the close button closes it.
    /// </summary>
    public class ShopUI : MonoBehaviour
    {
        public static ShopUI Instance { get; private set; }

        [Header("Sources")]
        public PlayerUpgrades upgrades;
        public Wallet wallet;
        public InputActionAsset actions;

        [Header("Layout")]
        public CanvasGroup group;
        public RectTransform panel;
        public Text coinsText;
        public RectTransform rowContainer;
        public ShopRow rowPrefab;
        public Button closeButton;

        [Header("Audio")]
        public AudioSource audioSource;
        public AudioClip purchaseClip;
        public AudioClip deniedClip;

        public bool IsOpen { get; private set; }

        readonly List<ShopRow> rows = new List<ShopRow>();
        InputAction interact;
        int openedFrame = -1;
        float shownCoins;

        void Awake()
        {
            Instance = this;
            if (group != null)
            {
                group.alpha = 0f;
                group.interactable = false;
                group.blocksRaycasts = false;
            }
            if (actions != null) interact = actions.FindActionMap("Player", true).FindAction("Interact", true);
            if (closeButton != null) closeButton.onClick.AddListener(Close);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (IsOpen) FirstPersonController.MenuOpen = false;
        }

        void OnEnable()
        {
            if (wallet != null) wallet.Changed += OnWalletChanged;
        }

        void OnDisable()
        {
            if (wallet != null) wallet.Changed -= OnWalletChanged;
        }

        void Start()
        {
            if (upgrades == null || rowPrefab == null || rowContainer == null) return;
            foreach (var def in upgrades.catalogue)
            {
                if (def == null) continue;
                var row = Instantiate(rowPrefab, rowContainer);
                row.Bind(def, this);
                rows.Add(row);
            }
            RefreshRows();
        }

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            openedFrame = Time.frameCount;
            FirstPersonController.MenuOpen = true;
            FirstPersonController.SetCursorCaptured(false);
            if (group != null)
            {
                group.interactable = true;
                group.blocksRaycasts = true;
            }
            if (panel != null) panel.localScale = Vector3.one * 0.92f;
            shownCoins = wallet != null ? wallet.Coins : 0;
            RefreshRows();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            FirstPersonController.MenuOpen = false;
            FirstPersonController.MenuClosedFrame = Time.frameCount;
            FirstPersonController.SetCursorCaptured(true);
            if (group != null)
            {
                group.interactable = false;
                group.blocksRaycasts = false;
            }
        }

        public void Buy(UpgradeDefinition def)
        {
            var result = upgrades.Purchase(def);
            if (result == PurchaseResult.Bought)
            {
                Play(purchaseClip, 0.8f);
                foreach (var row in rows) if (row.Definition == def) row.Flash();
            }
            else
            {
                Play(deniedClip, 0.6f);
            }
            RefreshRows();
        }

        void OnWalletChanged(int delta)
        {
            if (IsOpen) RefreshRows();
        }

        void RefreshRows()
        {
            if (upgrades == null) return;
            foreach (var row in rows) row.Refresh(upgrades, wallet);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (group != null) group.alpha = Mathf.MoveTowards(group.alpha, IsOpen ? 1f : 0f, dt * 8f);
            if (panel != null) panel.localScale = Vector3.Lerp(panel.localScale, Vector3.one, 1f - Mathf.Exp(-14f * dt));

            if (wallet != null && coinsText != null)
            {
                shownCoins = Mathf.Lerp(shownCoins, wallet.Coins, 1f - Mathf.Exp(-12f * dt));
                if (Mathf.Abs(shownCoins - wallet.Coins) < 0.5f) shownCoins = wallet.Coins;
                coinsText.text = Mathf.RoundToInt(shownCoins).ToString("N0");
            }

            if (!IsOpen || Time.frameCount == openedFrame) return;
            var kb = Keyboard.current;
            bool escape = kb != null && kb.escapeKey.wasPressedThisFrame;
            bool interactPressed = interact != null && interact.WasPressedThisFrame();
            if (escape || interactPressed) Close();
        }

        void Play(AudioClip clip, float volume)
        {
            if (audioSource != null && clip != null) audioSource.PlayOneShot(clip, volume);
        }
    }
}
