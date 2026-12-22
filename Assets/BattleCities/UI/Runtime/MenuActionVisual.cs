using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BattleCities.UI
{
    public sealed class MenuActionVisual : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler, IPointerExitHandler
    {
        Sprite normal,selected,disabled;TMP_Text caption;ArcadeTextStyles styles;Button button;bool focused,hovered;
        public void Configure(Sprite normalSprite,Sprite selectedSprite,Sprite disabledSprite,TMP_Text text,ArcadeTextStyles textStyles)
        {normal=normalSprite;selected=selectedSprite;disabled=disabledSprite;caption=text;styles=textStyles;button=GetComponent<Button>();Refresh();}
        public void Refresh()
        {
            if(!button)return;
            bool active=button.interactable&&(focused||hovered);
            button.image.sprite=!button.interactable&&disabled?disabled:active?selected:normal;
            button.image.color=Color.white;
            FitSkin();
            styles.ApplyCleanButton(caption,active);
        }
        void FitSkin()
        {
            if(!button||!button.image||!button.image.sprite)return;
            float height=button.image.rectTransform.rect.height;
            if(height>0)TvTitleHeaderLayout.FitSkin(button.image,height);
        }
        void OnRectTransformDimensionsChange(){FitSkin();}
        public void OnSelect(BaseEventData e){focused=true;Refresh();}
        public void OnDeselect(BaseEventData e){focused=false;Refresh();}
        public void OnPointerEnter(PointerEventData e){hovered=true;Refresh();}
        public void OnPointerExit(PointerEventData e){hovered=false;Refresh();}
        void OnEnable()
        {
            // Applying a screen layout can briefly hide the same selected button.
            // Unity keeps its selection without sending another OnSelect.
            focused = EventSystem.current && EventSystem.current.currentSelectedGameObject == gameObject;
            Refresh();
        }
        void OnDisable(){focused=hovered=false;}
    }
}
