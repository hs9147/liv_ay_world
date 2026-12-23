using UnityEngine;

namespace LivAy.World.View.Unity2D
{
    /// <summary>표현용 보행·방향·문짝. 보간된 이동만 읽고 권위 좌표를 수정하지 않는다.</summary>
    public sealed class ModelViewMotion : MonoBehaviour
    {
        public bool IsGate;
        private Transform _actor, _legL, _legR, _armL, _armR, _body, _gateL, _gateR;
        private Vector3 _lastPosition, _bodyRest;
        private float _phase, _yaw;
        public string VisualState { get; private set; } = "";

        private void Awake()
        {
            _legL = transform.Find("LegL"); _legR = transform.Find("LegR");
            _armL = transform.Find("ArmL"); _armR = transform.Find("ArmR");
            _body = transform.Find("Body"); _gateL = transform.Find("GateLeft"); _gateR = transform.Find("GateRight");
            if (_body != null) _bodyRest = _body.localPosition;
        }

        public void Bind(Transform actor)
        {
            _actor = actor; _lastPosition = actor.position; _phase = 0; _yaw = 0;
            if (!IsGate) { transform.localRotation = Quaternion.identity; Pose(0); }
        }

        public void ApplyState(string state)
        {
            VisualState = state ?? "";
            if (!IsGate) return;
            bool open = state == "open";
            if (_gateL != null) _gateL.localRotation = Quaternion.Euler(0, open ? 75f : 0f, 0);
            if (_gateR != null) _gateR.localRotation = Quaternion.Euler(0, open ? -75f : 0f, 0);
        }

        private void LateUpdate()
        {
            if (IsGate || _actor == null) return;
            Vector3 delta = _actor.position - _lastPosition;
            _lastPosition = _actor.position;
            float distance = delta.magnitude;
            if (distance > 0.0001f)
            {
                _phase += distance * 10f;
                _yaw = Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg + 180f;
                transform.localRotation = Quaternion.Euler(0, _yaw, 0);
                Pose(Mathf.Sin(_phase) * 24f);
            }
            else
            {
                Pose(0);
                if(VisualState=="greet" || VisualState=="greet_receiver")
                { if(_armR!=null) _armR.localRotation=Quaternion.Euler(-65f+Mathf.Sin(Time.unscaledTime*5f)*20f,0,0); }
                else if(VisualState=="work")
                {
                    float work=-35f+Mathf.Sin(Time.unscaledTime*4f)*25f;
                    if(_armL!=null) _armL.localRotation=Quaternion.Euler(work,0,0);
                    if(_armR!=null) _armR.localRotation=Quaternion.Euler(work,0,0);
                }
                else if(VisualState=="eat" || VisualState=="drink")
                { if(_armR!=null) _armR.localRotation=Quaternion.Euler(-105f,0,0); }
                else if(VisualState=="rest" && _body!=null) _body.localPosition=_bodyRest+new Vector3(0,-.10f,0);
            }
        }

        private void Pose(float stride)
        {
            if (_legL != null) _legL.localRotation = Quaternion.Euler(stride, 0, 0);
            if (_legR != null) _legR.localRotation = Quaternion.Euler(-stride, 0, 0);
            if (_armL != null) _armL.localRotation = Quaternion.Euler(-stride * .45f, 0, 0);
            if (_armR != null) _armR.localRotation = Quaternion.Euler(stride * .35f, 0, 0);
            if (_body != null) _body.localPosition = _bodyRest + new Vector3(0, Mathf.Abs(stride) * .0005f, 0);
        }
    }
}
