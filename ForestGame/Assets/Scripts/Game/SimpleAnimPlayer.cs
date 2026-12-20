using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// Atskaņo animāciju klipus pēc nosaukuma (Playables API), neatkarīgi no
// Animator kontroliera pārejām. Klipus meklē pēc atslēgvārdiem.
public class SimpleAnimPlayer : MonoBehaviour
{
    PlayableGraph graph;
    AnimationPlayableOutput output;
    AnimationClipPlayable current;
    AnimationClip currentClip;
    bool currentLoop;
    AnimationClip[] clips = new AnimationClip[0];
    readonly Dictionary<string[], AnimationClip> cache = new Dictionary<string[], AnimationClip>();

    static readonly string[] BadWords = { "back", "left", "right", "sit", "pivot", "inair", "somersault" };

    public static AnimationClip[] ClipsOf(Animator animator)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return new AnimationClip[0];
        return animator.runtimeAnimatorController.animationClips;
    }

    public void Init(Animator animator, AnimationClip[] sourceClips)
    {
        if (animator == null || sourceClips == null || sourceClips.Length == 0) return;
        clips = sourceClips;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        // Kontrolieris vairs nav vajadzīgs — klipus atskaņojam paši
        animator.runtimeAnimatorController = null;
        graph = PlayableGraph.Create(name + "_Anim");
        graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        output = AnimationPlayableOutput.Create(graph, "Animation", animator);
        graph.Play();
    }

    static string Norm(string s)
    {
        return s.ToLowerInvariant().Replace(" ", "").Replace("_", "").Replace("-", "").Replace("|", "");
    }

    public AnimationClip Find(string[] keys)
    {
        AnimationClip cached;
        if (cache.TryGetValue(keys, out cached)) return cached;

        AnimationClip result = null;
        foreach (string key in keys)
        {
            string k = Norm(key);
            int bestScore = int.MaxValue;
            foreach (AnimationClip clip in clips)
            {
                if (clip == null) continue;
                string n = Norm(clip.name);
                int score;
                if (n == k) score = 0;
                else if (n.Contains(k))
                {
                    score = 10 + (n.Length - k.Length);
                    foreach (string bad in BadWords)
                        if (n.Contains(bad) && !k.Contains(bad)) score += 50;
                }
                else continue;
                if (score < bestScore) { bestScore = score; result = clip; }
            }
            if (result != null) break;
        }
        cache[keys] = result;
        return result;
    }

    public bool Has(string[] keys) { return Find(keys) != null; }

    public bool Play(string[] keys, bool loop = true, bool restart = false, float speed = 1f)
    {
        if (!graph.IsValid()) return false;
        AnimationClip clip = Find(keys);
        if (clip == null) return false;
        if (clip == currentClip && !restart && current.IsValid())
        {
            current.SetSpeed(speed);
            currentLoop = loop;
            return true;
        }
        if (current.IsValid()) current.Destroy();
        current = AnimationClipPlayable.Create(graph, clip);
        current.SetApplyFootIK(false);
        current.SetTime(0);
        current.SetSpeed(speed);
        output.SetSourcePlayable(current);
        currentClip = clip;
        currentLoop = loop;
        return true;
    }

    public float ClipLength(string[] keys)
    {
        AnimationClip clip = Find(keys);
        return clip != null ? clip.length : 0f;
    }

    void Update()
    {
        if (!current.IsValid() || currentClip == null || currentClip.length <= 0f) return;
        double t = current.GetTime();
        if (currentLoop)
        {
            if (t >= currentClip.length) current.SetTime(t % currentClip.length);
        }
        else if (t >= currentClip.length)
        {
            current.SetTime(currentClip.length);
            current.SetSpeed(0);
        }
    }

    void OnDestroy()
    {
        if (graph.IsValid()) graph.Destroy();
    }
}
