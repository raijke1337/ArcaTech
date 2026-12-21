using System.Collections.Generic;
using Arcatech.Items;
using KBCore.Refs;
using SpankyBoy.JuiceUI.Free;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Arcatech.UI.MessageUI;

namespace Arcatech.UI
{
    [RequireComponent(typeof(PanelAnimator))]
    public class InventoryNotificationWindow : ValidatedMonoBehaviour
    {
        [SerializeField, Self] PanelAnimator animator;
        public PanelAnimator Animator => animator;
        const int Capacity = 4;
        readonly List<Row> rows = new();
        readonly Stack<Row> pool = new();
        RectTransform root;

        sealed class Row
        {
            public string Id;
            public bool Used;
            public int Amount;
            public float Age;
            public readonly RectTransform Rect;
            public readonly CanvasGroup Group;
            readonly Image stripe, picture;
            readonly TextMeshProUGUI caption, title, quantity, balance;

            public Row(Transform parent)
            {
                Rect = Shell(parent).rectTransform;
                Rect.sizeDelta = new Vector2(416,112);
                Group = Rect.gameObject.AddComponent<CanvasGroup>();
                stripe = Bar(Rect,"Status",408,0,8,96,Cyan);
                picture = Bar(Rect,"Item",16,48,48,48,Color.white);
                picture.preserveAspect = true;
                caption = Label(Rect,16,8,368,24,17,"");
                Bar(Rect,"Divider",16,40,376,1,Edge);
                title = Label(Rect,80,48,232,48,23,"");
                title.enableAutoSizing = true;
                title.fontSizeMin = 14;
                title.fontSizeMax = 23;
                title.overflowMode = TextOverflowModes.Ellipsis;
                quantity = Label(Rect,320,48,72,48,29,"");
                quantity.alignment = TextAlignmentOptions.MidlineRight;
                quantity.enableAutoSizing = true;
                quantity.fontSizeMax = 29;
                quantity.fontSizeMin = 15;
                balance = Label(Rect,80,80,232,24,17,"");
                balance.color = new Color32(145,160,184,255);
            }

            public void Bind(InventoryChangeNotification info, bool used)
            {
                var item = info.ChangedItem;
                Id = item.ID;
                Used = used;
                Age = 0;
                Amount += Mathf.Abs(info.ChangedQuantity);
                var desc = item.Description;
                picture.sprite = desc ? desc.Picture : null;
                picture.enabled = picture.sprite;
                title.text = desc ? desc.Title : Id;
                caption.text = used ? "USED" : "RECEIVED";
                stripe.color = caption.color = quantity.color = used ?
                    new Color32(255,184,74,255) : new Color32(94,230,168,255);
                Rect.GetComponent<TerminalShellGraphic>().SetAccent(stripe.color);
                quantity.text = (used ? "-" : "+") + Amount;
                title.rectTransform.sizeDelta = new Vector2(232,used ? 32 : 48);
                balance.text = "";
                if (used && info.InventorySnapshot != null)
                {
                    info.InventorySnapshot.ListInventory.TryGetValue(item,out int left);
                    balance.text = $"Remaining  {left:00}";
                }
                Rect.gameObject.SetActive(true);
            }
        }

        public void ShowText(InventoryChangeNotification info)
        {
            bool used = info.ChangeType == InventoryChangeType.Use;
            if ((!used && info.ChangeType != InventoryChangeType.PickUp) || info.ChangedItem == null) return;
            if (!root)
            {
                Prepare(this);
                root = (RectTransform)transform;
                root.anchorMin = root.anchorMax = new Vector2(.5f,.5f);
                root.pivot = Vector2.one;
                root.sizeDelta = new Vector2(416,472);
                animator.inAnimation = PanelAnimator.AnimationType.Fade;
                gameObject.AddComponent<RectMask2D>();
            }
            gameObject.SetActive(true);
            if (!animator.IsShownOrShowing) animator.Show();
            var row = rows.Find(r => r.Id == info.ChangedItem.ID && r.Used == used);
            if (row != null) rows.Remove(row);
            else
            {
                if (rows.Count == Capacity) Release(0);
                row = pool.Count > 0 ? pool.Pop() : new Row(transform);
                row.Amount = 0;
            }
            row.Bind(info,used);
            rows.Add(row);
            Render(0);
        }

        void Release(int index)
        {
            var row = rows[index];
            rows.RemoveAt(index);
            row.Rect.gameObject.SetActive(false);
            pool.Push(row);
        }

        void Update()
        {
            if (rows.Count == 0) return;
            Render(Time.deltaTime);
            if (rows.Count == 0) animator.Hide();
        }

        void Render(float dt)
        {
            var frame = SafeFrame(root);
            float top = Mathf.Clamp(frame.height - root.sizeDelta.y - 24,24,160);
            root.anchoredPosition = new Vector2(frame.xMax - 32,frame.yMax - top);
            float scale = Mathf.Min(1,(frame.width - 56) / root.sizeDelta.x,
                (frame.height - top - 24) / root.sizeDelta.y);
            root.localScale = Vector3.one * Mathf.Max(0,scale);
            for (int i = rows.Count-1; i >= 0; i--)
            {
                var r = rows[i];
                r.Age += dt;
                if (r.Age >= 3.25f) { Release(i); continue; }
                r.Group.alpha = Mathf.Clamp01((3.25f-r.Age)*4);
                r.Rect.anchoredPosition = new Vector2(64*Mathf.Pow(Mathf.Clamp01(1-r.Age*5),2),-120*i);
            }
        }

        void OnDisable()
        {
            while (rows.Count > 0) Release(0);
        }
    }
}
