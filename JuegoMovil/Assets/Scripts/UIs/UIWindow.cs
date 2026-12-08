using DG.Tweening;
using UnityEngine;

public class UIWindow : MonoBehaviour
{
    [Header("Data")]
    [SerializeField] private string _id;
    [Header("UI Settings")]
    [SerializeField] private RectTransform _canvasRectTransform;
    [SerializeField] private CanvasGroup _canvasGroup;
    [SerializeField] private bool _hideOnStart;

    [Header("Animation Settings")]
    [SerializeField] private float showDuration = 0.5f;
    [SerializeField] private float hideDuration = 0.5f;

    [SerializeField] private Ease showEase = Ease.OutBack;
    [SerializeField] private Ease hideEase = Ease.InBack;

    public CanvasGroup CanvasGroup => _canvasGroup;
    public RectTransform CanvasRectTransform => _canvasRectTransform;
    public string Id => _id;

    private RectTransform _cachedGroupRectTransform;
    private Tween _activeTween;
    private bool _isShowing;

    private void Start()
    {
        Initialize();
    }

    protected virtual void OnDestroy()
    {
        if (_activeTween != null)
        {
            _activeTween.Kill();
            _activeTween = null;
        }
    }

    public virtual void Initialize()
    {
        CacheGroupRectTransform();

        if (_hideOnStart)
        {
            Hide(true);
        }
    }

    private RectTransform CacheGroupRectTransform()
    {
        if (_cachedGroupRectTransform == null && _canvasGroup != null)
        {
            _cachedGroupRectTransform = _canvasGroup.GetComponent<RectTransform>();
        }

        return _cachedGroupRectTransform;
    }

    public virtual void Show(bool instant = false)
    {
        if (_canvasRectTransform == null) return;

        RectTransform groupRect = CacheGroupRectTransform();

        if (_activeTween != null)
        {
            _activeTween.Kill();
            _activeTween = null;
        }

        if (instant || groupRect == null)
        {
            _isShowing = false;
            if (groupRect != null) groupRect.localScale = Vector3.one;
            _canvasRectTransform.gameObject.SetActive(true);
            return;
        }

        _isShowing = true;
        groupRect.localScale = Vector3.zero;
        _canvasRectTransform.gameObject.SetActive(true);
        _activeTween = groupRect.DOScale(Vector3.one, showDuration)
            .SetEase(showEase)
            .SetUpdate(true)
            .OnComplete(() =>
            {
                _isShowing = false;
                _activeTween = null;
            });
    }

    public virtual void Hide(bool instant = false)
    {
        if (_canvasRectTransform == null) return;

        RectTransform groupRect = CacheGroupRectTransform();

        if (instant || groupRect == null)
        {
            if (_activeTween != null)
            {
                _activeTween.Kill();
                _activeTween = null;
            }

            _isShowing = false;
            _canvasRectTransform.gameObject.SetActive(false);
            return;
        }

        if (_isShowing)
        {
            if (_activeTween != null)
            {
                _activeTween.Kill();
                _activeTween = null;
            }

            _isShowing = false;
        }
        else if (_activeTween != null)
        {
            _activeTween.Kill();
            _activeTween = null;
        }

        _activeTween = groupRect.DOScale(Vector3.zero, hideDuration)
            .SetEase(hideEase)
            .SetUpdate(true)
            .OnComplete(() =>
            {
                _activeTween = null;
                if (_canvasRectTransform != null)
                {
                    _canvasRectTransform.gameObject.SetActive(false);
                }
            });
    }
}
