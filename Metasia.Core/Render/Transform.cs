using SkiaSharp;

namespace Metasia.Core.Render
{
    public class Transform
    {
        /// <summary>
        /// 論理座標(中央が0)
        /// </summary>
        public SKPoint Position { get; set; } = SKPoint.Empty;

        /// <summary>
        /// スケール(1.0で100%) 0%以下にはならない
        /// </summary>
        public float Scale
        {
            get => _scale;
            set => _scale = Math.Max(value, 0f);
        }

        /// <summary>
        /// 回転角度(度数法)
        /// </summary>
        public float Rotation { get; set; } = 0.0f;

        /// <summary>
        /// 不透明度(0.0で透明、1.0で不透明)
        /// </summary>
        public float Alpha
        {
            get => _alpha;
            set => _alpha = Math.Clamp(value, 0f, 1f);
        }

        /// <summary>
        /// 移動無し、等倍、回転無し、不透明
        /// </summary>
        public static Transform Identity { get; } = new Transform();

        private float _scale = 1.0f;
        private float _alpha = 1.0f;

        public Transform Add(Transform transform)
        {
            ArgumentNullException.ThrowIfNull(transform);
            return new Transform
            {
                Position = this.Position + transform.Position,
                Scale = this.Scale * transform.Scale,
                Rotation = this.Rotation + transform.Rotation,
                Alpha = this.Alpha * transform.Alpha
            };
        }

        /// <summary>
        /// この変換を親、引数を子として合成した変換を返す。
        /// 親の拡大と回転を子の位置に反映する。回転の向きはCompositorの描画に合わせ、
        /// 正の角度は画面上で時計回りになる。
        /// </summary>
        internal Transform ComposeChild(Transform child)
        {
            ArgumentNullException.ThrowIfNull(child);
            float radians = Rotation * (MathF.PI / 180f);
            float cos = MathF.Cos(radians);
            float sin = MathF.Sin(radians);
            float scaledX = child.Position.X * Scale;
            float scaledY = child.Position.Y * Scale;
            return new Transform
            {
                Position = new SKPoint(
                    Position.X + (scaledX * cos) + (scaledY * sin),
                    Position.Y - (scaledX * sin) + (scaledY * cos)),
                Scale = Scale * child.Scale,
                Rotation = Rotation + child.Rotation,
                Alpha = Alpha * child.Alpha
            };
        }
    }
}
