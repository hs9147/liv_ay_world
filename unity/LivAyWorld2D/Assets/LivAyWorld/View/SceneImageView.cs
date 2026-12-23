using System;
using UnityEngine;

namespace LivAy.World.View.Unity2D
{
    /// <summary>셸이 전달한 텍스처를 표시한다. 생성·통신·커널 변경은 하지 않는다.</summary>
    public sealed class SceneImageView : MonoBehaviour
    {
        private SpriteRenderer _renderer;
        private Sprite _sprite;
        private Texture2D _texture;
        private GameObject _ground;

        public void Apply(Texture2D texture, int width, int height, GameObject ground)
        {
            if (_renderer == null) _renderer = gameObject.AddComponent<SpriteRenderer>();
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), 1f);
            _renderer.sprite = sprite;
            _renderer.sortingOrder = 0;
            if (_sprite != null) Destroy(_sprite);
            if (_texture != null) Destroy(_texture);
            _sprite = sprite;
            _texture = texture;
            float scale = Math.Max(width * ViewSpace.TileSize / texture.width,
                height * ViewSpace.TileSize / texture.height);
            transform.localScale = new Vector3(scale, scale, 1f);
            transform.localPosition = new Vector3((width - 1) * ViewSpace.TileSize / 2f,
                (height - 1) * ViewSpace.TileSize / 2f, 0f);
            if (_ground != null && _ground != ground) _ground.SetActive(true);
            _ground = ground;
            if (_ground != null) _ground.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_ground != null) _ground.SetActive(true);
            if (_sprite != null) Destroy(_sprite);
            if (_texture != null) Destroy(_texture);
        }
    }
}
