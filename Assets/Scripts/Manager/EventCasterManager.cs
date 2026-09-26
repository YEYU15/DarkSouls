using UnityEngine;

public class EventCasterManager : ActorManagerInterface
{
    public string EventName;
    public bool Active = true;
    public Vector3 offset = new Vector3(0, 0, 1.5f);

    void Start()
    {
        if (actorManager == null)
        {
            actorManager = GetComponentInParent<ActorManager>();
        }
    }

    void Update()
    {

    }
}
