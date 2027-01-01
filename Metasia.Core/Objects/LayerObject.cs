using Metasia.Core.Graphics;
using Metasia.Core.Render;
using Metasia.Core.Sounds;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Serialization;
using Metasia.Core.Objects.AudioEffects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Objects.VisualEffects;
using Metasia.Core.Attributes;
using Metasia.Core.Objects.Parameters;

namespace Metasia.Core.Objects
{
    [Serializable]
    public class LayerObject : IMetasiaObject, IRenderable, IAudible
    {
        /// <summary>
        /// オブジェクト固有のID
        /// </summary>
        public string Id { get; set; } = String.Empty;

        /// <summary>
        /// オブジェクトを有効にするか
        /// </summary>
        public bool IsActive { get; set; } = true;

        private readonly List<ClipObject> _objects = new();
        private readonly ReadOnlyCollection<ClipObject> _objectsView;

        /// <summary>
        /// レイヤーに属するクリップ。原則同じフレームに2個以上あってはならない。
        /// 追加と削除は編集操作のAPIを通して行い、この一覧は直接変更できない。
        /// </summary>
        [XmlIgnore]
        public IReadOnlyList<ClipObject> Objects => _objectsView;

        /// <summary>
        /// シリアライズ専用のクリップの一覧。直接変更しないこと。
        /// getterは複製を返すため、返した配列への変更はレイヤーに影響しない。
        /// </summary>
        [XmlArray("Objects")]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public ClipObject[] SerializableObjects
        {
            get => _objects.ToArray();
            set
            {
                _objects.Clear();
                if (value is not null)
                {
                    _objects.AddRange(value);
                }
            }
        }

        [EditableProperty("AudioVolume")]
        [ValueRange(0, 99999, 0, 200)]
        public MetaDoubleParam Volume { get; set; } = new MetaDoubleParam(100);

        public List<AudioEffectBase> AudioEffects { get; set; } = new();

        public List<VisualEffectBase> VisualEffects { get; set; } = new();

        /// <summary>
        /// レイヤー名
        /// </summary>
        [EditableProperty("LayerName")]
        public string Name { get; set; }

        public LayerObject(string id, string LayerName)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("ID cannot be null or whitespace", nameof(id));
            }
            Id = id;
            Name = LayerName;
            _objectsView = _objects.AsReadOnly();
        }

        public LayerObject()
        {
            Name = string.Empty;
            _objectsView = _objects.AsReadOnly();
        }

        internal bool ContainsClip(ClipObject clip)
        {
            return _objects.Contains(clip);
        }

        internal int IndexOfClip(ClipObject clip)
        {
            return _objects.IndexOf(clip);
        }

        internal void AddClip(ClipObject clip)
        {
            ArgumentNullException.ThrowIfNull(clip);
            _objects.Add(clip);
        }

        internal void InsertClip(int index, ClipObject clip)
        {
            ArgumentNullException.ThrowIfNull(clip);
            _objects.Insert(index, clip);
        }

        internal bool RemoveClip(ClipObject clip)
        {
            return _objects.Remove(clip);
        }

        public async Task<IRenderNode> RenderAsync(RenderContext context, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            List<IRenderable> ApplicateObjects = new();
            foreach (var obj in Objects)
            {
                if (obj.IsExistFromFrame(context.Frame) && obj is IRenderable && obj.IsActive)
                {
                    ApplicateObjects.Add((IRenderable)obj);
                }
            }

            if (ApplicateObjects.Count == 0) return new NormalRenderNode();

            var nodes = new List<IRenderNode>();

            foreach (var obj in ApplicateObjects)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var node = await obj.RenderAsync(context, cancellationToken);
                if (node is NormalRenderNode)
                {
                    nodes.Add(node);
                }
                else if (node is GroupControlRenderNode)
                {
                    // GroupControlRenderNodeがフレームに含まれる場合はこれをそのまま返す
                    return node;
                }
                else if (node is CameraControlRenderNode)
                {
                    // CameraControlRenderNodeがフレームに含まれる場合はこれをそのまま返す
                    return node;
                }
            }

            return new NormalRenderNode()
            {
                Children = nodes,
            };
        }

        /// <summary>
        /// 指定されたオブジェクトを指定された範囲で重複せず配置できるかどうかを判定する
        /// </summary>
        /// <param name="objectToCheck">配置を確認するオブジェクト</param>
        /// <param name="newStartFrame">新しい開始フレーム</param>
        /// <param name="newEndFrame">新しい終了フレーム</param>
        /// <returns>配置可能ならtrue, 不可能ならfalse</returns>

        public bool CanPlaceObjectAt(ClipObject objectToCheck, int newStartFrame, int newEndFrame)
        {
            return TimelineValidator.CanPlace(objectToCheck, Objects, newStartFrame, newEndFrame);
        }

        public async Task<IAudioChunk> GetAudioChunkAsync(GetAudioContext context)
        {
            double framerate = context.ProjectFrameRate;

            long requestStartSample = context.StartSamplePosition;
            long requestEndSample = context.StartSamplePosition + context.RequiredLength;

            IAudioChunk resultChunk = new AudioChunk(context.Format, context.RequiredLength);

            foreach (var obj in Objects.OfType<ClipObject>().OfType<IAudible>())
            {
                var clipObject = (ClipObject)obj;
                if (!clipObject.IsActive) continue;
                if (clipObject.StartFrame > clipObject.EndFrame) continue;
                var clipRange = clipObject.Range;
                long objStartSample = clipRange.StartSamplePosition(context.Format.SampleRate, framerate);
                long objEndSample = clipRange.EndSamplePosition(context.Format.SampleRate, framerate);

                long overlapStartSample = Math.Max(requestStartSample, objStartSample);
                long overlapEndSample = Math.Min(requestEndSample, objEndSample);

                if (overlapStartSample >= overlapEndSample)
                {
                    continue;
                }

                long childStartPosition = overlapStartSample - objStartSample;
                long overlapLength = overlapEndSample - overlapStartSample;

                // 子オブジェクトの長さを計算
                double childDuration = clipRange.FrameCount / framerate;
                var chunk = await obj.GetAudioChunkAsync(context.CreateChildContext(childStartPosition, overlapLength, childDuration));
                // クリップ音量は各クリップ内で適用済みのため、ここでは加算のみ行う
                for (int i = 0; i < overlapLength; i++)
                {
                    for (int ch = 0; ch < context.Format.ChannelCount; ch++)
                    {
                        long sourceIndex = i * context.Format.ChannelCount + ch;
                        long resultIndex = (overlapStartSample - requestStartSample + i) * context.Format.ChannelCount + ch;
                        resultChunk.Samples[resultIndex] += chunk.Samples[sourceIndex];
                    }
                }
            }

            // LayerObject全体の長さを計算（配下のクリップの範囲を考慮）
            int layerStartFrame = Objects.Count > 0 ? Objects.Min(o => o.StartFrame) : 0;
            int layerEndFrame = Objects.Count > 0 ? Math.Max(layerStartFrame, Objects.Max(o => o.EndFrame)) : 0;
            var layerRange = new FrameRange(layerStartFrame, layerEndFrame);
            double layerDuration = layerRange.FrameCount / framerate;

            // レイヤー音量を適用（クリップ音量は各クリップ内で適用済みのため、レイヤー音量はミックス結果に1回だけ適用する）
            double layerGain = (Volume?.Value ?? 100) / 100.0;
            if (layerGain != 1.0)
            {
                for (long i = 0; i < resultChunk.Samples.Length; i++)
                {
                    resultChunk.Samples[i] *= layerGain;
                }
            }

            // レイヤーエフェクトはレイヤー先頭（最初のクリップの開始位置）を基準に適用する
            long layerStartSample = layerRange.StartSamplePosition(context.Format.SampleRate, framerate);
            long layerRelativePosition = Math.Max(0, context.StartSamplePosition - layerStartSample);
            GetAudioContext layerContext = context.CreateChildContext(layerRelativePosition, context.RequiredLength, layerDuration);
            AudioEffectContext effectContext = new(this, layerContext);

            foreach (var effect in AudioEffects)
            {
                if (!effect.IsActive) continue;
                resultChunk = effect.Apply(resultChunk, effectContext);
            }

            return resultChunk;
        }
    }
}
