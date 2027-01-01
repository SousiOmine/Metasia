using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Xml.Serialization;
using Metasia.Core.Render;
using Metasia.Core.Sounds;
using Metasia.Core.Objects.AudioEffects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Objects.VisualEffects;
using Metasia.Core.Attributes;
using Metasia.Core.Objects.Parameters;
using SkiaSharp;

namespace Metasia.Core.Objects
{
    /// <summary>
    /// タイムライン専用のオブジェクト
    /// </summary>
    [Serializable]
    public class TimelineObject : IMetasiaObject, IRenderable, IAudible
    {
        /// <summary>
        /// タイムラインの最大長
        /// </summary>
        public static readonly int MAX_LENGTH = int.MaxValue;

        /// <summary>
        /// オブジェクト固有のID
        /// </summary>
        public string Id { get; set; } = string.Empty;

        /// <summary>
        /// オブジェクトを有効にするか
        /// </summary>
        public bool IsActive { get; set; } = true;

        /// <summary>
        /// 選択範囲の開始フレーム
        /// </summary>
        public int SelectionStart { get; set; } = 0;

        /// <summary>
        /// 選択範囲の終了フレーム
        /// </summary>
        public int SelectionEnd { get; set; } = 600;

        private readonly List<LayerObject> _layers = new();
        private readonly ReadOnlyCollection<LayerObject> _layersView;

        /// <summary>
        /// タイムラインに属するレイヤー。格納順に描画される。
        /// 追加と削除は編集操作のAPIを通して行い、この一覧は直接変更できない。
        /// </summary>
        [XmlIgnore]
        public IReadOnlyList<LayerObject> Layers => _layersView;

        /// <summary>
        /// シリアライズ専用のレイヤーの一覧。直接変更しないこと。
        /// getterは複製を返すため、返した配列への変更はタイムラインに影響しない。
        /// </summary>
        [XmlArray("Layers")]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public LayerObject[] SerializableLayers
        {
            get => _layers.ToArray();
            set
            {
                _layers.Clear();
                if (value is not null)
                {
                    _layers.AddRange(value);
                }
            }
        }

        [EditableProperty("AudioVolume")]
        [ValueRange(0, 99999, 0, 200)]
        public MetaDoubleParam Volume { get; set; } = new MetaDoubleParam(100);

        public List<AudioEffectBase> AudioEffects { get; set; } = new();

        public List<VisualEffectBase> VisualEffects { get; set; } = new();

        public TimelineObject(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("ID cannot be null or whitespace", nameof(id));
            }
            Id = id;
            _layersView = _layers.AsReadOnly();
        }

        public TimelineObject()
        {
            _layersView = _layers.AsReadOnly();
        }

        internal bool ContainsLayer(LayerObject layer)
        {
            return _layers.Contains(layer);
        }

        internal int IndexOfLayer(LayerObject layer)
        {
            return _layers.IndexOf(layer);
        }

        internal void AddLayer(LayerObject layer)
        {
            ArgumentNullException.ThrowIfNull(layer);
            _layers.Add(layer);
        }

        internal void InsertLayer(int index, LayerObject layer)
        {
            ArgumentNullException.ThrowIfNull(layer);
            _layers.Insert(index, layer);
        }

        internal bool RemoveLayer(LayerObject layer)
        {
            return _layers.Remove(layer);
        }

        internal int RemoveAllLayers(Predicate<LayerObject> match)
        {
            ArgumentNullException.ThrowIfNull(match);
            return _layers.RemoveAll(match);
        }

        internal void ClearLayers()
        {
            _layers.Clear();
        }

        public async Task<IRenderNode> RenderAsync(RenderContext context, CancellationToken cancellationToken = default)
        {
            return await RenderExecuteAsync(context, cancellationToken);
        }

        public async Task<IAudioChunk> GetAudioChunkAsync(GetAudioContext context)
        {
            double framerate = context.ProjectFrameRate;

            // 要求範囲の開始フレームを計算
            int startFrame = (int)(context.StartSamplePosition * framerate / context.Format.SampleRate);
            var activeGroupControls = GetActiveGroupControlsAtFrame(startFrame);

            IAudioChunk resultChunk = new AudioChunk(context.Format, context.RequiredLength);

            for (int layerIndex = 0; layerIndex < Layers.Count; layerIndex++)
            {
                var layer = Layers[layerIndex];
                if (!layer.IsActive) continue;

                // このレイヤーに適用されるグループ制御を取得
                var applicableControls = activeGroupControls
                    .Where(c => IsControlApplicableToLayer(c.control, c.layerIndex, layerIndex))
                    .ToList();

                var chunk = await layer.GetAudioChunkAsync(context);

                // グループ制御の音量ゲインを計算
                double groupGain = 1.0;
                foreach (var (control, _) in applicableControls)
                {
                    groupGain *= control.Volume.Value / 100;
                }

                // グループ制御のエフェクトを適用
                IAudioChunk processedChunk = chunk;
                if (applicableControls.Count > 0)
                {
                    // ゲインを適用
                    if (groupGain != 1.0)
                    {
                        for (long i = 0; i < context.RequiredLength; i++)
                        {
                            for (int ch = 0; ch < context.Format.ChannelCount; ch++)
                            {
                                long index = i * context.Format.ChannelCount + ch;
                                processedChunk.Samples[index] *= groupGain;
                            }
                        }
                    }

                    // 各グループ制御のエフェクトを順次適用
                    foreach (var (control, _) in applicableControls)
                    {
                        if (control.AudioEffects.Count > 0)
                        {
                            // グループ制御の長さを計算（制御オブジェクトの期間）
                            if (control.StartFrame > control.EndFrame) continue;
                            var controlRange = new FrameRange(control.StartFrame, control.EndFrame);
                            double controlDuration = controlRange.FrameCount / framerate;
                            // エフェクトの時間基準を制御オブジェクトの開始位置に揃える（クリップと同じ挙動）
                            long controlStartSample = controlRange.StartSamplePosition(context.Format.SampleRate, framerate);
                            long controlRelativePosition = Math.Max(0, context.StartSamplePosition - controlStartSample);
                            var controlContext = context.CreateChildContext(controlRelativePosition, context.RequiredLength, controlDuration);
                            AudioEffectContext effectContext = new AudioEffectContext(control, controlContext);

                            foreach (var effect in control.AudioEffects)
                            {
                                if (!effect.IsActive) continue;
                                processedChunk = effect.Apply(processedChunk, effectContext);
                            }
                        }
                    }
                }

                // 処理後のチャンクを結果に加算
                for (long i = 0; i < context.RequiredLength; i++)
                {
                    for (int ch = 0; ch < context.Format.ChannelCount; ch++)
                    {
                        long sourceIndex = i * context.Format.ChannelCount + ch;
                        long resultIndex = i * context.Format.ChannelCount + ch;
                        resultChunk.Samples[resultIndex] += processedChunk.Samples[sourceIndex];
                    }
                }
            }

            // タイムライン音量を適用（クリップ音量・レイヤー音量はそれぞれの階層で適用済みのため、ミックス結果に1回だけ適用する）
            double timelineGain = (Volume?.Value ?? 100) / 100.0;
            if (timelineGain != 1.0)
            {
                for (long i = 0; i < resultChunk.Samples.Length; i++)
                {
                    resultChunk.Samples[i] *= timelineGain;
                }
            }

            // TimelineObject全体の長さを計算（実際のクリップの範囲）
            int lastFrame = GetLastFrameOfClips();
            double timelineDuration = new FrameRange(0, Math.Max(0, lastFrame)).FrameCount / framerate;

            var timelineContext = context.CreateChildContext(context.StartSamplePosition, context.RequiredLength, timelineDuration);
            AudioEffectContext timelineEffectContext = new AudioEffectContext(this, timelineContext);

            foreach (var effect in AudioEffects)
            {
                if (!effect.IsActive) continue;
                resultChunk = effect.Apply(resultChunk, timelineEffectContext);
            }

            return resultChunk;
        }

        /// <summary>
        /// 配下のすべてのクリップの中で最も後ろのフレーム位置を取得する
        /// </summary>
        /// <returns>最も後ろのクリップのEndFrame。クリップが存在しない場合は0を返す。</returns>
        public int GetLastFrameOfClips()
        {
            int lastFrame = 0;

            foreach (var layer in Layers)
            {
                foreach (var clip in layer.Objects)
                {
                    if (clip.EndFrame > lastFrame)
                    {
                        lastFrame = clip.EndFrame;
                    }
                }
            }

            return lastFrame;
        }

        private readonly record struct GroupControlRange(int StartLayerIndex, int EndLayerIndexExclusive, GroupControlRenderNode Node)
        {
            public bool Contains(int layerIndex)
            {
                return layerIndex >= StartLayerIndex && layerIndex < EndLayerIndexExclusive;
            }
        }

        /// <summary>
        /// レイヤー範囲を指定してレンダリングを行う
        /// </summary>
        /// <param name="context"></param>
        /// <param name="cancellationToken"></param>
        /// <param name="layerStartIndex">開始レイヤーインデックス</param>
        /// <param name="layerEndIndex">終了レイヤーインデックス（-1の場合は最後のレイヤーまで）</param>
        /// <returns></returns>
        private async Task<NormalRenderNode> RenderExecuteAsync(
            RenderContext context,
            CancellationToken cancellationToken = default,
            int layerStartIndex = 0,
            int layerEndIndex = -1)
        {
            cancellationToken.ThrowIfCancellationRequested();
            layerStartIndex = Math.Max(0, layerStartIndex);
            if (layerEndIndex < 0)
            {
                layerEndIndex = Layers.Count;
            }
            layerEndIndex = Math.Min(Layers.Count, layerEndIndex);

            int count = Math.Max(0, layerEndIndex - layerStartIndex);

            // 制御レイヤー（グループ制御・カメラ制御を持つレイヤー）のノードだけを先に作る。
            // 内容レイヤーは描画が必要になるまで作らない。カメラの対象範囲は別の呼び出しで描くため、
            // ここで作ると二重に描いてしまう。
            var layerNodes = new IRenderNode?[count];
            for (int i = 0; i < count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var layer = Layers[layerStartIndex + i];
                if (layer.IsActive && HasActiveControlObject(layer, context.Frame))
                {
                    layerNodes[i] = await layer.RenderAsync(context, cancellationToken);
                }
            }

            // グループ制御の適用範囲をレイヤー番号の区間として解く
            var groupRanges = new List<GroupControlRange>();
            for (int i = 0; i < count; i++)
            {
                if (layerNodes[i] is GroupControlRenderNode groupNode)
                {
                    var (rangeStart, rangeEnd) = CreateScopeRange(layerStartIndex + i, groupNode.ScopeLayerTarget, layerStartIndex, layerEndIndex);
                    if (rangeStart <= rangeEnd)
                    {
                        groupRanges.Add(new GroupControlRange(rangeStart, rangeEnd + 1, groupNode));
                    }
                }
            }

            var nodes = new List<IRenderNode>();
            for (int i = 0; i < count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int layerIndex = layerStartIndex + i;

                var layerNode = layerNodes[i];
                if (layerNode is null)
                {
                    var layer = Layers[layerIndex];
                    if (!layer.IsActive)
                    {
                        continue;
                    }
                    layerNode = await layer.RenderAsync(context, cancellationToken);
                }

                switch (layerNode)
                {
                    case NormalRenderNode normalNode:
                        {
                            IRenderNode node = normalNode;
                            ApplyGroupControls(node, groupRanges, layerIndex);
                            nodes.Add(node);
                            break;
                        }
                    case CameraControlRenderNode cameraNode:
                        {
                            var (rangeStart, rangeEnd) = CreateScopeRange(layerIndex, cameraNode.ScopeLayerTarget, layerStartIndex, layerEndIndex);
                            var targetLayersNode = rangeStart <= rangeEnd
                                ? await RenderExecuteAsync(context, cancellationToken, rangeStart, rangeEnd + 1)
                                : new NormalRenderNode();

                            IRenderNode renderedNode = await RenderCameraAsync(context, cameraNode, targetLayersNode, cancellationToken);
                            ApplyGroupControls(renderedNode, groupRanges, layerIndex);
                            nodes.Add(renderedNode);
                            // カメラの対象範囲はまとめて合成済みのため、対象範囲のレイヤーは飛ばす
                            i = Math.Max(i, rangeEnd - layerStartIndex);
                            break;
                        }
                }
            }

            return new NormalRenderNode()
            {
                Children = nodes,
            };
        }

        private static bool HasActiveControlObject(LayerObject layer, int frame)
        {
            foreach (var obj in layer.Objects)
            {
                if (obj.IsActive && obj.IsExistFromFrame(frame) && obj is GroupControlObject or CameraControlObject)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 指定したレイヤーに適用されるグループ制御を、レイヤーの下位側にあるものから順に適用する。
        /// 上位のグループ制御は下位のグループ制御を含めた結果に掛かる。
        /// </summary>
        private static void ApplyGroupControls(IRenderNode node, List<GroupControlRange> groupRanges, int layerIndex)
        {
            for (int i = groupRanges.Count - 1; i >= 0; i--)
            {
                if (groupRanges[i].Contains(layerIndex))
                {
                    ApplyGroupControl(node, groupRanges[i].Node);
                }
            }
        }

        /// <summary>
        /// 制御が置かれたレイヤーの下位レイヤーのうち、制御が適用される範囲を計算する。
        /// 範囲は[Start, End]の閉区間で、指定したレイヤー範囲の内側に収まる。
        /// </summary>
        private static (int Start, int End) CreateScopeRange(int controlLayerIndex, LayerTarget target, int layerStartIndex, int layerEndIndex)
        {
            long start = (long)controlLayerIndex + 1;
            long endExclusive = Math.Min((long)layerEndIndex, start + target.ToScopeCount());
            int clampedStart = (int)Math.Max(layerStartIndex, start);
            int clampedEndExclusive = (int)Math.Max(clampedStart, endExclusive);
            return (clampedStart, clampedEndExclusive - 1);
        }

        private async Task<IRenderNode> RenderCameraAsync(
            RenderContext context,
            CameraControlRenderNode cameraNode,
            NormalRenderNode targetLayersNode,
            CancellationToken cancellationToken)
        {
            var compositor = new Compositor();
            var info = new SKImageInfo((int)context.RenderResolution.Width, (int)context.RenderResolution.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
            using var surface = context.SurfaceFactory.CreateSurface(info);
            var canvas = surface.Canvas;
            await compositor.ProcessNodeAsync(canvas, targetLayersNode, context.ProjectResolution, context.RenderResolution, cancellationToken);
            IRenderNode renderedNode = new NormalRenderNode()
            {
                Image = context.SurfaceFactory.Snapshot(surface, context.PreferRasterOutput),
                LogicalSize = new SKSize(context.ProjectResolution.Width, context.ProjectResolution.Height),
                Transform = cameraNode.Transform,
            };

            if (cameraNode.VisualEffectContext is not null && renderedNode is NormalRenderNode normalRenderNode && normalRenderNode.Image is not null)
            {
                var effectResult = VisualEffectPipeline.ApplyEffects(
                    normalRenderNode.Image,
                    cameraNode.VisualEffects,
                    cameraNode.VisualEffectContext);
                normalRenderNode.Image = effectResult.Image;
                normalRenderNode.LogicalSize = effectResult.LogicalSize;
            }

            return renderedNode;
        }

        private static void ApplyGroupControl(
            IRenderNode node,
            GroupControlRenderNode groupNode)
        {
            node.Transform = groupNode.Transform.ComposeChild(node.Transform);
            ApplyGroupEffect(node, groupNode);

            foreach (var child in node.Children)
            {
                ApplyGroupControl(child, groupNode);
            }
        }

        private static void ApplyGroupEffect(IRenderNode node, GroupControlRenderNode groupNode)
        {
            if (node is NormalRenderNode normalNode && normalNode.Image is not null)
            {
                VisualEffectContext? effectContext = CreateGroupVisualEffectContext(groupNode, normalNode);
                if (effectContext is not null)
                {
                    var effectResult = VisualEffectPipeline.ApplyEffects(
                        normalNode.Image,
                        groupNode.VisualEffects,
                        effectContext);
                    normalNode.Image = effectResult.Image;
                    normalNode.LogicalSize = effectResult.LogicalSize;
                    normalNode.ImageCacheKey = effectResult.ImageCacheKey;
                }
            }
        }

        private static VisualEffectContext? CreateGroupVisualEffectContext(
            GroupControlRenderNode groupNode,
            NormalRenderNode targetNode)
        {
            VisualEffectContext? baseContext = groupNode.VisualEffectContext;
            if (baseContext is null)
            {
                return null;
            }

            return new VisualEffectContext(
                baseContext.Frame,
                baseContext.RelativeFrame,
                baseContext.ClipLength,
                baseContext.ProjectResolution,
                baseContext.RenderResolution,
                targetNode.LogicalSize,
                baseContext.ImageCache,
                baseContext.SurfaceFactory,
                baseContext.PreferRasterOutput,
                targetNode.ImageCacheKey);
        }

        /// <summary>
        /// 指定したフレームでアクティブなGroupControlObjectを収集する
        /// </summary>
        /// <param name="frame">フレーム位置</param>
        /// <returns>(GroupControlObject, 配置レイヤーインデックス)のリスト</returns>
        private List<(GroupControlObject control, int layerIndex)> GetActiveGroupControlsAtFrame(int frame)
        {
            var activeControls = new List<(GroupControlObject, int)>();

            for (int layerIndex = 0; layerIndex < Layers.Count; layerIndex++)
            {
                var layer = Layers[layerIndex];
                if (!layer.IsActive) continue;

                foreach (var obj in layer.Objects.OfType<GroupControlObject>())
                {
                    if (obj.IsActive && obj.IsExistFromFrame(frame))
                    {
                        activeControls.Add((obj, layerIndex));
                    }
                }
            }

            return activeControls;
        }

        /// <summary>
        /// グループ制御が指定したレイヤーに適用されるかどうかを判定する
        /// </summary>
        /// <param name="control">グループ制御オブジェクト</param>
        /// <param name="controlLayerIndex">制御が配置されたレイヤーインデックス</param>
        /// <param name="targetLayerIndex">判定対象のレイヤーインデックス</param>
        /// <returns>適用される場合はtrue</returns>
        private bool IsControlApplicableToLayer(GroupControlObject control, int controlLayerIndex, int targetLayerIndex)
        {
            // 制御は下位レイヤーにのみ適用される
            if (targetLayerIndex <= controlLayerIndex)
                return false;

            if (control.TargetLayers.IsInfinite)
                return true;

            // 対象レイヤー数が制限されている場合
            int layerDistance = targetLayerIndex - controlLayerIndex;
            return layerDistance <= control.TargetLayers.LayerCount;
        }
    }
}
