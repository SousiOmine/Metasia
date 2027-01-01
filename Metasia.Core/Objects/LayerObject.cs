using Metasia.Core.Graphics;
using Metasia.Core.Render;
using Metasia.Core.Sounds;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Text.Json.Serialization;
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

        /// <summary>
        /// レイヤーに属するオブジェクト 原則同じフレームに2個以上オブジェクトがあってはならない
        /// </summary>
        [JsonInclude]
        public ObservableCollection<ClipObject> Objects { get; private set; }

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
            Objects = new();
        }

        public LayerObject()
        {
            Name = string.Empty;
            Objects = new();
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
            //新しい範囲がそもそも無効なら弾く
            if (newStartFrame > newEndFrame) return false;

            var newRange = new FrameRange(newStartFrame, newEndFrame);

            //範囲内に重複があるかどうか
            foreach (var existingObject in Objects)
            {
                //同じオブジェクトは除外
                if (existingObject.Id == objectToCheck.Id) continue;

                if (existingObject.StartFrame <= existingObject.EndFrame
                    && newRange.Overlaps(new FrameRange(existingObject.StartFrame, existingObject.EndFrame)))
                {
                    return false;
                }
            }

            return true;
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
                        resultChunk.Samples[resultIndex] = Math.Max(-1.0, Math.Min(1.0, resultChunk.Samples[resultIndex]));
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
                    resultChunk.Samples[i] = Math.Max(-1.0, Math.Min(1.0, resultChunk.Samples[i] * layerGain));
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
