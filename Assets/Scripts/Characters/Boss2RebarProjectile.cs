using System.Collections;
using UnityEngine;

public class Boss2RebarProjectile : MonoBehaviour
{
    private Rigidbody2D body;
    private BoxCollider2D box;
    private SpriteRenderer art;
    private Collider2D target;
    private PlayerHealth health;
    private Transform owner;
    private Vector2 velocity;
    private float damage,remaining;
    private bool hitPlayer,broken;
    private readonly RaycastHit2D[] hits=new RaycastHit2D[32];
    private readonly Collider2D[] overlaps=new Collider2D[32];
    private ContactFilter2D filter;

    public void Initialize(Sprite sprite,Material material,Vector2 artSize,Rect hitbox,Vector2 direction,float speed,float damageValue,float lifetime,Collider2D targetCollider,PlayerHealth targetHealth,Transform source)
    {
        target=targetCollider;health=targetHealth;owner=source;damage=damageValue;remaining=lifetime;velocity=direction*speed;
        transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(direction.y,direction.x)*Mathf.Rad2Deg-90);
        body=gameObject.AddComponent<Rigidbody2D>();body.bodyType=RigidbodyType2D.Kinematic;body.gravityScale=0;
        box=gameObject.AddComponent<BoxCollider2D>();box.isTrigger=true;box.size=new Vector2(Mathf.Max(.01f,hitbox.width),Mathf.Max(.01f,hitbox.height));box.offset=hitbox.center;
        var child=new GameObject("Visual");child.transform.SetParent(transform,false);art=child.AddComponent<SpriteRenderer>();art.sprite=sprite;art.sharedMaterial=material;art.sortingOrder=12;
        if(sprite!=null){child.transform.localScale=new Vector3(artSize.x/sprite.bounds.size.x,artSize.y/sprite.bounds.size.y,1);child.transform.localPosition=-Vector3.Scale(sprite.bounds.center,child.transform.localScale);}
        filter=ContactFilter2D.noFilter;filter.useTriggers=true;
    }
    private bool IsObstacle(Collider2D other)=>other!=null && other!=box && other!=target && !other.isTrigger && (owner==null || !other.transform.IsChildOf(owner));
    private void HitPlayer()
    {
        if(hitPlayer || health==null)return;hitPlayer=true;
        health.TryTakeDamage(new AttackHit(damage,target.bounds.center,velocity.normalized,0,AttackHitSource.Boss));
    }
    private void FixedUpdate()
    {
        if(broken || body==null || Time.timeScale<=0)return;
        remaining-=Time.fixedDeltaTime;if(remaining<=0 || owner==null || health==null || health.IsDead){Destroy(gameObject);return;}
        Physics2D.SyncTransforms();
        int count=box.Overlap(filter,overlaps);
        for(int i=0;i<count;i++)if(IsObstacle(overlaps[i])){Break();return;}
        for(int i=0;i<count;i++)if(overlaps[i]==target)HitPlayer();
        float length=velocity.magnitude*Time.fixedDeltaTime;
        count=box.Cast(velocity.normalized,filter,hits,length);
        float stop=length;bool obstacle=false;
        for(int i=0;i<count;i++)if(IsObstacle(hits[i].collider) && hits[i].distance<=stop){stop=hits[i].distance;obstacle=true;}
        for(int i=0;i<count;i++)if(hits[i].collider==target && hits[i].distance<=stop)HitPlayer();
        if(obstacle){body.position+=velocity.normalized*stop;Break();}
        else body.MovePosition(body.position+velocity.normalized*stop);
    }
    private void Break(){broken=true;box.enabled=false;StartCoroutine(Shatter());}
    private IEnumerator Shatter()
    {
        art.enabled=false;
        var pieces=new SpriteRenderer[3];var starts=new Vector3[3];
        for(int i=0;i<3;i++){
            var go=new GameObject("Rebar fragment");go.transform.SetParent(transform,false);
            starts[i]=new Vector3(0,(i-1)*.8f,0);go.transform.localPosition=starts[i];go.transform.localScale=Vector3.Scale(art.transform.localScale,new Vector3(1,.22f,1));
            pieces[i]=go.AddComponent<SpriteRenderer>();pieces[i].sprite=art.sprite;pieces[i].sharedMaterial=art.sharedMaterial;pieces[i].sortingOrder=art.sortingOrder;
        }
        float elapsed=0;
        while(elapsed<.25f){elapsed+=Time.deltaTime;for(int i=0;i<3;i++){pieces[i].color=new Color(1,1,1,1-elapsed/.25f);pieces[i].transform.localPosition=starts[i]+new Vector3((i-1)*elapsed*3,-elapsed*2,0);pieces[i].transform.localRotation=Quaternion.Euler(0,0,(i-1)*elapsed*240);}yield return null;}
        Destroy(gameObject);
    }
}
