using UnityEngine;

[ExecuteAlways, DisallowMultipleComponent, DefaultExecutionOrder(100)]
[RequireComponent(typeof(Boss1ProximityAttack), typeof(Boss1PrototypeModel))]
public sealed class Boss1SlamSpriteVisual : MonoBehaviour
{
    [SerializeField] private Sprite[] meleeImpactFrames;
    [SerializeField] private AnimationClip sweepAnimation;
    [SerializeField] private AnimationClip punchAnimation;
    [SerializeField] private AnimationClip slamAnimation;
    [SerializeField] private Sprite idleSprite;
    [SerializeField] private AnimationClip rushAnimation;
    [SerializeField] private AnimationClip leapAnimation;
    [SerializeField] private AnimationClip backstepAnimation;
    [SerializeField] private AnimationClip defeatAnimation;
    [SerializeField] private AnimationClip entranceAnimation;
    [SerializeField] private float idleReferenceSpriteHeight = 7.8625f;
    [Tooltip("클립에서 양 주먹이 처음 바닥에 닿는 시간")]
    [SerializeField, Min(0f)] private float contactTime = 0.82f;
    [Tooltip("클립에서 충격 흡수가 끝나고 회복하는 시간")]
    [SerializeField, Min(0f)] private float recoveryStartTime = 1.02f;
    [Tooltip("기본 자세의 투명 여백을 제외한 그림 높이 / 모든 프레임에 공통인 PPU")]
    [SerializeField, Min(0.01f)] private float referenceSpriteHeight = 4.86875f;
    [Tooltip("1·2타 공통 기본 자세 높이 / PPU. 프레임마다 배율을 바꾸지 않음")]
    [SerializeField, Min(0.01f)] private float meleeReferenceSpriteHeight = 4.71875f;
    [Tooltip("이동 프레임의 기본 자세 높이 / PPU. 근접 원화 배율과 별개로 유지")]
    [SerializeField, Min(0.01f)] private float movementReferenceSpriteHeight = 4.71875f;

    private Boss1ProximityAttack owner;
    private Boss1PrototypeModel prototype;
    private SpriteRenderer visual, meleeImpact;
    private Boss1AttackHitboxes hitboxes;
    private Boss1BoostRush rush;
    private Boss1LeapSlam leap;
    private Boss1Backstep backstep;
    private Boss1BoostStep boostStep;
    private Boss1RearMissiles rearMissiles;

    // Other presentation components attach to the sampled sprite, including its pivot and facing.
    public SpriteRenderer BodyRenderer => visual;
    private const float EntranceContactTime = 0.6f;
    private float entranceTime = -1f;
    private Vector2 entranceScale = Vector2.one;
    private float defeatTime = -1f;

    public void SetDefeatTime(float time) => defeatTime = time;

    public void PoseEntranceFall(float progress)
    {
        entranceTime = Mathf.Lerp(0f, EntranceContactTime - .01f, progress);
        float stretch = Mathf.SmoothStep(0f, 1f, progress);
        entranceScale = new Vector2(1f - .06f * stretch, 1f + .13f * stretch);
    }

    public void PoseEntranceLanding(float progress)
    {
        entranceTime = Mathf.Lerp(EntranceContactTime, 1f, progress);
        float compression = 1f - Mathf.SmoothStep(0f, 1f, progress);
        entranceScale = new Vector2(1f + .06f * compression, 1f - .14f * compression);
    }

    public void ClearEntrancePose()
    {
        entranceTime = -1f;
        entranceScale = Vector2.one;
    }

    private void OnEnable()
    {
        owner = GetComponent<Boss1ProximityAttack>();
        prototype = GetComponent<Boss1PrototypeModel>();
        hitboxes = GetComponent<Boss1AttackHitboxes>();
        rush = GetComponent<Boss1BoostRush>();
        leap = GetComponent<Boss1LeapSlam>();
        backstep = GetComponent<Boss1Backstep>();
        boostStep = GetComponent<Boss1BoostStep>();
        rearMissiles = GetComponent<Boss1RearMissiles>();
    }

    private void CreateVisual()
    {
        if (visual != null) return;
        var child = new GameObject("Slam Sprite");
        child.hideFlags = HideFlags.HideAndDontSave;
        child.transform.SetParent(transform, false);
        visual = child.AddComponent<SpriteRenderer>();
        child.AddComponent<Animator>().enabled = false;
        var original = GetComponent<SpriteRenderer>();
        if (original != null)
        {
            if (original.sharedMaterial != null) visual.sharedMaterial = original.sharedMaterial;
            visual.sortingLayerID = original.sortingLayerID;
            visual.sortingOrder = original.sortingOrder;
        }
        visual.enabled = false;
    }

    private void LateUpdate()
    {
        if (meleeImpact != null) meleeImpact.enabled = false;
        if (visual != null) visual.transform.localRotation = Quaternion.identity;
        if (Application.isPlaying && defeatTime >= 0f && defeatAnimation != null)
        {
            CreateVisual();
            defeatAnimation.SampleAnimation(visual.gameObject, Mathf.Min(defeatTime, defeatAnimation.length));
            float defeatScale = 3.45f * owner.Height / Mathf.Max(0.01f, idleReferenceSpriteHeight);
            visual.transform.localScale = new Vector3(defeatScale, defeatScale, 1f);
            visual.flipX = owner.Facing < 0f;
            visual.enabled = true;
            prototype.SetBodyVisible(false);
            return;
        }

        // 등장 연출처럼 전투 제어가 꺼져 있어도 실제 원화를 유지한다.
        if (owner != null && idleSprite != null && (!Application.isPlaying || !owner.isActiveAndEnabled))
        {
            CreateVisual();
            if (Application.isPlaying && entranceTime >= 0f && entranceAnimation != null)
                entranceAnimation.SampleAnimation(visual.gameObject, entranceTime);
            else
                visual.sprite = idleSprite;
            float idleScale = 3.45f * owner.Height / Mathf.Max(.01f, idleReferenceSpriteHeight);
            visual.transform.localScale = new Vector3(idleScale * entranceScale.x, idleScale * entranceScale.y, 1f);
            var original = GetComponent<SpriteRenderer>();
            visual.flipX = Application.isPlaying ? owner.Facing < 0f : original != null && original.flipX;
            visual.enabled = true;
            prototype.SetBodyVisible(false);
            return;
        }
        int attack = owner != null ? owner.Timeline.Attack : 0;
        if (owner != null && owner.isActiveAndEnabled && attack == 0 && ShowMovement()) return;
        AnimationClip clip = attack == 1 ? sweepAnimation : attack == 2 ? punchAnimation : attack == 3 ? slamAnimation : null;
        bool show = owner != null && owner.isActiveAndEnabled && clip != null;
        if (!show)
        {
            if (visual != null) visual.enabled = false;
            if (prototype != null) prototype.SetBodyVisible(true);
            return;
        }

        CreateVisual();
        var clock = owner.Timeline;
        float progress = Mathf.Clamp01(clock.StageProgress);
        float contact = Mathf.Clamp(attack == 3 ? contactTime : 0.65f, 0f, clip.length);
        float recovery = Mathf.Clamp(attack == 3 ? recoveryStartTime : 0.8f, contact, clip.length);
        // 전투 시간은 유지하고 접촉 그림을 3타 판정 시작에 맞춤.
        float sampleTime = clock.CurrentStage == BossMeleeTimeline.Stage.Windup ? Mathf.Lerp(0f, contact, progress) :
            clock.CurrentStage == BossMeleeTimeline.Stage.Active ? Mathf.Lerp(contact, recovery, progress) :
            Mathf.Lerp(recovery, clip.length, progress);
        clip.SampleAnimation(visual.gameObject, sampleTime);
        // 예고 시작 때 정한 방향으로만 회전. 도형 모델과 같은 회전 시간을 사용.
        float facing = owner.Facing;
        if (attack == 3 && clock.Elapsed < owner.TurnDuration && owner.TurnDuration > 0f)
            facing = Mathf.Lerp(owner.PreviousFacing, owner.Facing,
                Mathf.SmoothStep(0f, 1f, clock.Elapsed / owner.TurnDuration));
        visual.flipX = false;
        // 기존 임시 보스 높이(플레이어 기준 높이의 3.45배)에 맞춤.
        float referenceHeight = attack == 3 ? referenceSpriteHeight : meleeReferenceSpriteHeight;
        float scale = 3.45f * owner.Height / Mathf.Max(0.01f, referenceHeight);
        float crouch = clock.CurrentStage == BossMeleeTimeline.Stage.Windup ?
            Mathf.SmoothStep(0f, attack == 1 ? .085f : attack == 2 ? .025f : .05f, progress) : 0f;
        visual.transform.localScale = new Vector3(scale * facing * (1f + crouch * .5f), scale * (1f - crouch), 1f);
        visual.enabled = visual.sprite != null;
        if (clock.CurrentStage == BossMeleeTimeline.Stage.Active) ShowMeleeImpact(attack, progress);
        if (prototype != null) prototype.SetBodyVisible(!visual.enabled);
    }

    private void ShowMeleeImpact(int attack, float progress)
    {
        const int framesPerAttack = 3;
        int frameIndex = (attack - 1) * framesPerAttack +
            Mathf.Min(framesPerAttack - 1, Mathf.FloorToInt(progress * framesPerAttack));
        if (meleeImpactFrames == null || frameIndex >= meleeImpactFrames.Length || hitboxes == null) return;
        Sprite frame = meleeImpactFrames[frameIndex];
        if (frame == null) return;

        if (meleeImpact == null)
        {
            var child = new GameObject("Melee impact sprite");
            child.hideFlags = HideFlags.HideAndDontSave;
            child.transform.SetParent(transform, false);
            meleeImpact = child.AddComponent<SpriteRenderer>();
            meleeImpact.sharedMaterial = visual.sharedMaterial;
            meleeImpact.sortingLayerID = visual.sortingLayerID;
            meleeImpact.sortingOrder = visual.sortingOrder + 1;
        }

        hitboxes.GetArea(attack, out var center, out var size);
        center.x *= owner.Facing;
        Vector2 nativeSize = frame.rect.size / frame.pixelsPerUnit;
        meleeImpact.sprite = frame;
        meleeImpact.flipX = owner.Facing < 0f;
        meleeImpact.transform.localPosition = center;
        meleeImpact.transform.localScale = new Vector3(size.x / nativeSize.x, size.y / nativeSize.y, 1f);
        meleeImpact.color = new Color(1f, 1f, 1f, Mathf.Lerp(1f, .18f, progress * progress));
        meleeImpact.enabled = true;
    }

    // Sample presentation from the combat phase, including shortened warnings and early wall stops.
    private bool ShowMovement()
    {
        AnimationClip clip = null;
        float time = 0f;
        float facing = owner.Facing;
        float height = movementReferenceSpriteHeight;
        float compression = 0f;
        float lean = 0f;
        if (rush != null && rush.BlocksActions && rushAnimation != null)
        {
            clip = rushAnimation;
            facing = rush.Facing;
            float p = Mathf.Clamp01(rush.StageProgress);
            if (rush.Stage == Boss1BoostRush.RushStage.Windup)
            {
                compression = .07f * p;
                lean = -facing * 5f * p;
            }
            else if (rush.Stage == Boss1BoostRush.RushStage.Moving)
            {
                compression = .11f;
                lean = -facing * 6f;
            }
            switch (rush.Stage)
            {
                case Boss1BoostRush.RushStage.Windup: time = Mathf.Lerp(0f, .849f, p); break;
                case Boss1BoostRush.RushStage.Moving: time = Mathf.Lerp(.85f, 1.399f, p); break;
                case Boss1BoostRush.RushStage.Braking: time = Mathf.Lerp(1.4f, 2f, p); break;
                default: time = 2f; break;
            }
        }
        else if (leap != null && leap.IsBusy && leapAnimation != null)
        {
            clip = leapAnimation;
            float p = Mathf.Clamp01(leap.Progress);
            if (leap.CurrentPhase == Boss1LeapSlam.Phase.Windup) compression = .10f * p;
            if (leap.CurrentPhase == Boss1LeapSlam.Phase.Impact) compression = .14f * (1f - p);
            switch (leap.CurrentPhase)
            {
                case Boss1LeapSlam.Phase.Windup: time = Mathf.Lerp(0f, .799f, p); break;
                case Boss1LeapSlam.Phase.Airborne: time = Mathf.Lerp(.8f, 1.499f, p); break;
                case Boss1LeapSlam.Phase.Impact: time = Mathf.Lerp(1.5f, 1.649f, p); break;
                default: time = Mathf.Lerp(1.65f, 2.2f, p); break;
            }
        }
        else if (backstep != null && backstep.IsBusy && backstepAnimation != null)
        {
            clip = backstepAnimation;
            facing = backstep.Facing;
            float p = Mathf.Clamp01(backstep.Progress);
            switch (backstep.CurrentPhase)
            {
                case Boss1Backstep.Phase.Windup: time = Mathf.Lerp(0f, .349f, p); break;
                case Boss1Backstep.Phase.Moving: time = Mathf.Lerp(.35f, .649f, p); break;
                default: time = Mathf.Lerp(.65f, .95f, p); break;
            }
        }
        else if (idleSprite != null && rearMissiles != null && rearMissiles.isActiveAndEnabled && rearMissiles.HasLiveMissiles)
        {
            // 후방 미사일은 추진기가 달린 Idle 원본 자세와 크기를 유지.
            height = idleReferenceSpriteHeight;
            facing = rearMissiles.Facing;
        }
        else if (idleSprite != null && !owner.BodyBusy)
        {
            height = idleReferenceSpriteHeight;
            // Boost steps use the original body while their movement and exhaust remain phase driven.
            if (boostStep != null && boostStep.IsBusy) facing = boostStep.Facing;
        }
        else return false;

        CreateVisual();
        if (clip != null) clip.SampleAnimation(visual.gameObject, time);
        else visual.sprite = idleSprite;
        float scale = 3.45f * owner.Height / Mathf.Max(.01f, height);
        visual.transform.localScale = new Vector3(scale * facing * (1f + compression * .5f), scale * (1f - compression), 1f);
        visual.transform.localRotation = Quaternion.Euler(0f, 0f, lean);
        visual.flipX = false;
        visual.enabled = visual.sprite != null;
        prototype.SetBodyVisible(!visual.enabled);
        return true;
    }

    private void OnDisable()
    {
        if (prototype != null) prototype.SetBodyVisible(true);
        if (meleeImpact != null)
        {
            meleeImpact.enabled = false;
            if (Application.isPlaying) Destroy(meleeImpact.gameObject);
            else DestroyImmediate(meleeImpact.gameObject);
            meleeImpact = null;
        }
        if (visual == null) return;
        visual.enabled = false;
        if (Application.isPlaying) Destroy(visual.gameObject);
        else DestroyImmediate(visual.gameObject);
        visual = null;
    }
}
