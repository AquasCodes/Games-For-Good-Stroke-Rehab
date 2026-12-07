using UnityEngine;

namespace AICompanion
{
    // Fires the "IdleAction" Animator trigger after 10s of no Talking/Listening,
    // repeating every 10s the companion stays idle. Reads Animator bools that
    // AvatarBody.SetMood() already sets; does not touch AvatarKit code.
    [RequireComponent(typeof(Animator))]
    public class BirdIdleActionTrigger : MonoBehaviour
    {
        [SerializeField] Animator animator;
        [SerializeField] float idleThreshold = 10f;
        [SerializeField] string idleStateName = "Idle";
        [SerializeField] string talkingParam = "Talking";
        [SerializeField] string listeningParam = "Listening";
        [SerializeField] string triggerParam = "IdleAction";

        float _silenceTimer;
        bool _hasTalkingParam;
        bool _hasListeningParam;

        void Awake()
        {
            if (animator == null) animator = GetComponent<Animator>();
            foreach (var p in animator.parameters)
            {
                if (p.type == AnimatorControllerParameterType.Bool && p.name == talkingParam) _hasTalkingParam = true;
                if (p.type == AnimatorControllerParameterType.Bool && p.name == listeningParam) _hasListeningParam = true;
            }
        }

        void Update()
        {
            bool talking = _hasTalkingParam && animator.GetBool(talkingParam);
            bool listening = _hasListeningParam && animator.GetBool(listeningParam);

            if (talking || listening)
            {
                _silenceTimer = 0f;
                return;
            }

            _silenceTimer += Time.deltaTime;

            if (_silenceTimer >= idleThreshold && animator.GetCurrentAnimatorStateInfo(0).IsName(idleStateName))
            {
                animator.SetTrigger(triggerParam);
                _silenceTimer = 0f;
            }
        }
    }
}
