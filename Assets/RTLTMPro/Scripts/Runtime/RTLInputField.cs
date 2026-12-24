using TMPro;
using UnityEngine;

namespace RTLTMPro
{
    /// <summary>
    ///     Makes right-to-left text typed into a <see cref="TMP_InputField"/> readable. Add it next to the input field and
    ///     use a normal <see cref="TextMeshProUGUI"/> as the text component.
    ///     An input field needs one shown character per typed character, in typing order, for its caret, delete and
    ///     selection, so an <see cref="RTLTextMeshPro"/> (which reverses and can shorten the text) does not work there.
    ///     Here <see cref="TMP_InputField.text"/> and the text component keep the typed text. Only what TMP draws from it is
    ///     joined (see <see cref="RTLInputShaper"/>), and TMP lays it out from the right.
    ///     Text that does not start with a right-to-left letter is left alone.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(1000)]
    [RequireComponent(typeof(TMP_InputField))]
    [AddComponentMenu("UI/RTLTMPro - Input Field Support")]
    public class RTLInputField : MonoBehaviour, ITextPreprocessor
    {
        [SerializeField] private AramaicScript aramaicScript = AramaicScript.Persian;

        [Tooltip("Show typed English digits as Persian ones inside right-to-left text. The value of the field keeps the typed digits.")]
        [SerializeField] private bool farsiNumbers = true;

        private readonly RTLInputShaper shaper = new RTLInputShaper();
        private TMP_InputField field;
        private TMP_Text label;
        private RectTransform caret;
        private HorizontalAlignmentOptions originalAlignment;
        private Vector2 originalPosition;
        private bool applying;
        private bool lettersRightToLeft;
        private float[] lefts = new float[64];
        private float[] rights = new float[64];
        private TMP_FontAsset zeroWidthFont;
        private int zeroWidth;

        private void Awake()
        {
            field = GetComponent<TMP_InputField>();
            label = field.textComponent;
            if (label == null || label is RTLTextMeshPro)
            {
                Debug.LogWarning("RTLInputField needs a TextMeshProUGUI (not an RTLTextMeshPro) as the text component of the input field.", this);
                label = null;
                enabled = false;
                return;
            }
            originalAlignment = label.horizontalAlignment;
            originalPosition = label.rectTransform.anchoredPosition;
        }

        private void OnEnable()
        {
            if (label == null)
                return;
            label.textPreprocessor = this;
            label.RegisterDirtyVerticesCallback(ApplyDirection);
            label.OnPreRenderText += PlaceCharacters;
            ApplyDirection();
            label.havePropertiesChanged = true;
            label.SetAllDirty();
        }

        private void OnDisable()
        {
            if (label == null)
                return;
            label.UnregisterDirtyVerticesCallback(ApplyDirection);
            label.OnPreRenderText -= PlaceCharacters;
            if (ReferenceEquals(label.textPreprocessor, this))
                label.textPreprocessor = null;
        }

        private void ApplyDirection()
        {
            if (applying)
                return;
            applying = true;
            string text = label.text ?? string.Empty;
            lettersRightToLeft = TextUtils.IsRTLInput(text);
            var placeholder = field.placeholder as TMP_Text;
            bool rightToLeftPlaceholder = placeholder != null && placeholder.isRightToLeftText;
            // An empty field starts on the side its placeholder reads from.
            bool fromRight = lettersRightToLeft || (rightToLeftPlaceholder && text.Trim('\u200B').Length == 0);
            if (label.isRightToLeftText != fromRight)
            {
                label.isRightToLeftText = fromRight;
                if (originalAlignment == HorizontalAlignmentOptions.Left)
                    label.horizontalAlignment = fromRight ? HorizontalAlignmentOptions.Right : originalAlignment;
                label.rectTransform.anchoredPosition = originalPosition;
                MoveCaretWithLabel();
            }
            if (rightToLeftPlaceholder && originalAlignment == HorizontalAlignmentOptions.Left && placeholder.horizontalAlignment == HorizontalAlignmentOptions.Left)
                placeholder.horizontalAlignment = HorizontalAlignmentOptions.Right;
            applying = false;
        }

        public string PreprocessText(string text)
        {
            shaper.Clear();
            if (string.IsNullOrEmpty(text) || !label.isRightToLeftText || !TextUtils.IsRTLInput(text))
                return text;
            return shaper.Shape(text, aramaicScript, farsiNumbers, label.richText, ZeroWidthCharacter());
        }

        // TMP reports the left edge of every right-to-left character as both its start and its end. The input field
        // takes them as "caret before" and "caret after", so give it the edges in reading order.
        private void PlaceCharacters(TMP_TextInfo info)
        {
            HideZeroWidth(info);
            if (!label.isRightToLeftText)
                return;
            int count = info.characterCount;
            if (count > info.characterInfo.Length)
                return;
            if (lefts.Length < count)
            {
                System.Array.Resize(ref lefts, Mathf.NextPowerOfTwo(count));
                System.Array.Resize(ref rights, Mathf.NextPowerOfTwo(count));
            }
            TMP_CharacterInfo[] characters = info.characterInfo;
            for (int i = 0; i < count; i++)
            {
                lefts[i] = characters[i].origin;
                if (i > 0 && characters[i - 1].lineNumber == characters[i].lineNumber)
                    rights[i] = lefts[i - 1];
                else
                {
                    float width = characters[i].textElement?.glyph != null ? characters[i].textElement.glyph.metrics.horizontalAdvance * characters[i].scale : 0f;
                    rights[i] = lefts[i] + (characters[i].character == '\u200B' || characters[i].character == '\n' ? 0f : width);
                }
            }
            bool mapped = shaper.MappedLength > 0 && shaper.MappedLength <= count;
            for (int i = 0; i < count; i++)
            {
                int place = mapped && i < shaper.MappedLength ? shaper.PlaceOf(i) : i;
                bool leftToRight = place != i || (mapped && i < shaper.MappedLength && RTLInputShaper.IsLeftToRight(characters[i].character));
                if (characters[place].lineNumber != characters[i].lineNumber)
                {
                    place = i;
                    leftToRight = false;
                }
                float start = leftToRight ? lefts[place] : rights[place];
                float end = leftToRight ? rights[place] : lefts[place];
                characters[i].origin = start;
                characters[i].xAdvance = end;
                characters[i].bottomLeft.x = characters[i].topLeft.x = start;
                characters[i].bottomRight.x = characters[i].topRight.x = end;
            }
        }

        // Some fonts give U+2060 or the direction marks a real width, so take the first one that has none.
        private int ZeroWidthCharacter()
        {
            TMP_FontAsset font = label.font;
            if (font != null && ReferenceEquals(font, zeroWidthFont))
                return zeroWidth;
            zeroWidthFont = font;
            zeroWidth = 0x200B;
            foreach (int c in new[] { 0x061C, 0x2060 }) // unlike U+200B these do not allow a line break
            {
                if (font != null && font.characterLookupTable.TryGetValue((uint)c, out TMP_Character character) && character.glyph != null
                    && character.glyph.metrics.horizontalAdvance == 0f && character.glyph.metrics.width == 0f)
                {
                    zeroWidth = c;
                    break;
                }
            }
            return zeroWidth;
        }

        // TMP draws the padding around an empty glyph, which shows as a tiny mark (also next to the caret in English).
        private static void HideZeroWidth(TMP_TextInfo info)
        {
            for (int i = 0; i < info.characterCount && i < info.characterInfo.Length; i++)
            {
                TMP_CharacterInfo character = info.characterInfo[i];
                if (!character.isVisible || !RTLInputShaper.IsInvisible(character.character))
                    continue;
                Vector3[] vertices = info.meshInfo[character.materialReferenceIndex].vertices;
                for (int k = 0; k < 4 && character.vertexIndex + k < vertices.Length; k++)
                    vertices[character.vertexIndex + k] = Vector3.zero;
            }
        }

        // The input field scrolls long text back to its left end when a letter is deleted; keep the caret in view.
        private void LateUpdate()
        {
            if (label == null || !field.isFocused || !lettersRightToLeft || field.textViewport == null || field.lineType != TMP_InputField.LineType.SingleLine)
                return;
            TMP_TextInfo info = label.textInfo;
            int position = field.caretPosition;
            if (info == null || info.characterCount == 0 || position < 0 || position > info.characterCount)
                return;
            float x = position == 0 ? info.characterInfo[0].origin : info.characterInfo[position - 1].xAdvance;
            Rect view = field.textViewport.rect;
            x = field.textViewport.InverseTransformPoint(label.transform.TransformPoint(new Vector3(x, 0f, 0f))).x;
            float shift = x < view.xMin ? view.xMin - x : x > view.xMax ? view.xMax - x : 0f;
            if (Mathf.Abs(shift) < 0.5f)
                return;
            label.rectTransform.anchoredPosition += new Vector2(shift, 0f);
            MoveCaretWithLabel();
        }

        private void MoveCaretWithLabel()
        {
            if (caret == null)
            {
                TMP_SelectionCaret found = label.transform.parent != null ? label.transform.parent.GetComponentInChildren<TMP_SelectionCaret>(true) : null;
                if (found == null)
                    return;
                caret = found.rectTransform;
            }
            caret.anchoredPosition = label.rectTransform.anchoredPosition;
        }
    }
}
