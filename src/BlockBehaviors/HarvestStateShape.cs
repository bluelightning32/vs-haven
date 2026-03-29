using System;
using System.Collections.Generic;
using System.Linq;

using Newtonsoft.Json;

using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace Haven.BlockBehaviors;

public class HarvestStateShape {
  /// <summary>
  /// The block ripeness must be at least this large to use this shape.
  /// </summary>
  [JsonProperty]
  public float MinRipe = 0.0F;

  /// <summary>
  /// The block ripeness must be less than this to use this entry.
  /// </summary>
  [JsonProperty]
  public float EndRipe = float.PositiveInfinity;

  /// <summary>
  /// Shape to use. If this is null, then the block's default shape is used. The
  /// texture overrides still apply if the default shape is used.
  /// </summary>
  [JsonProperty]
  public CompositeShape Shape = null;

  /// <summary>
  /// Texture overrides by texture name. The block's texture dictionary is used
  /// for any textures missing in the overrides dictionary.
  /// </summary>
  [JsonProperty]
  public Dictionary<string, CompositeTexture> Textures = null;

  /// <summary>
  /// A block attribute name to read textures from instead of using the textures
  /// attribute in the behavior. This is used for fruitingbush to point the
  /// dispenser to the "textureMapping" attribute in the block.
  /// </summary>
  [JsonProperty]
  public string TexturesAttribute = null;

  /// <summary>
  /// By default the textures default domain is the domain of the block.
  /// However, this field can be used to override the default domain. This is
  /// used in fruitingbush to point the textures to the "game" domain instead of
  /// "haven".
  ///
  /// This field is only used with TexturesAttribute. It has no effect when
  /// Textures is used.
  /// </summary>
  [JsonProperty]
  public string TexturesDefaultDomain = null;

  /// <summary>
  /// These perform a search and replace on the texture path strings. For each
  /// key: value entry, {key} is searched for and replaced with value. This is
  /// used in fruitingbush to replace {healthstate} and {berrystate} in the
  /// texture paths.
  /// </summary>
  [JsonProperty]
  public Dictionary<string, string> TextureReplaceStrings = [];

  /// <summary>
  /// Overrides the IgnoreElements field in the CompositeShape. This is useful
  /// when the default shape is used.
  /// </summary>
  [JsonProperty]
  public string[] IgnoreElements = null;

  /// <summary>
  /// When true, ignore the SelectiveElements field on the shape.
  /// </summary>
  [JsonProperty]
  public bool ClearSelectiveElements = false;

  /// <summary>
  /// For shape elements that do not define a climate or season colormap,
  /// default to the color maps in the block.
  /// </summary>
  [JsonProperty]
  public bool DefaultToBlockColorMaps = true;

  /// <summary>
  /// For shape elements that define a climate or season colormap, override
  /// their value with the block's color map. This field does not alter shapes
  /// that do not define a custom color map.
  /// </summary>
  [JsonProperty]
  public bool OverrideShapeColorMaps = false;

  private MeshData[] _meshes = null;

  /// <summary>
  /// Returns the final texture overrides dictionary. This is called internally.
  /// It is marked public only for testing purposes.
  /// </summary>
  /// <returns>texture overrides</returns>
  public Dictionary<string, CompositeTexture>
  ResolveTextureOverrides(IAssetManager assetManager, ILogger logger,
                          Block block) {
    Dictionary<string, CompositeTexture> textures = null;
    if (Textures != null) {
      textures = Textures;
    } else if (TexturesAttribute != null) {
      string domain = TexturesDefaultDomain ?? block.Code.Domain;
      textures =
          block.Attributes[TexturesAttribute]
              .AsObject<Dictionary<string, CompositeTexture>>(null, domain);
      if (textures == null) {
        return null;
      }
    } else {
      return null;
    }
    foreach ((string key, CompositeTexture texture) in textures) {
      texture.Base.Path = ReplaceTextureStrings(texture.Base.Path);
      if (texture.Alternates != null) {
        foreach (CompositeTexture alternate in texture.Alternates) {
          alternate.Base.Path = ReplaceTextureStrings(alternate.Base.Path);
        }
      }
    }
    return textures;
  }

  private string ReplaceTextureStrings(string input) {
    if (TextureReplaceStrings == null) {
      return input;
    }
    foreach ((string search, string replace) in TextureReplaceStrings) {
      input = input.Replace($"{{{search}}}", replace);
    }
    return input;
  }

  public void Resolve(ICoreClientAPI capi, Block block) {
    List<MeshData> meshes = [];
    CompositeShape shape = Shape ?? block.Shape;
    shape = shape.Clone();
    if (ClearSelectiveElements) {
      shape.SelectiveElements = null;
    }
    if (IgnoreElements != null) {
      shape.IgnoreElements = IgnoreElements;
    }
    foreach (CompositeShape alt in shape.Alternates ?? []) {
      if (ClearSelectiveElements) {
        alt.SelectiveElements = null;
      }
      if (IgnoreElements != null) {
        alt.IgnoreElements = IgnoreElements;
      }
    }
    shape.LoadAlternates(capi.Assets, capi.Logger);
    byte climateColorMapIndex = 0;
    if (DefaultToBlockColorMaps && block.ClimateColorMapResolved != null) {
      climateColorMapIndex =
          (byte)(block.ClimateColorMapResolved.RectIndex + 1);
    }
    byte seasonColorMapIndex = 0;
    if (DefaultToBlockColorMaps && block.SeasonColorMapResolved != null) {
      seasonColorMapIndex = (byte)(block.SeasonColorMapResolved.RectIndex + 1);
    }

    OverlayTextureSource textureSource =
        new(capi, block.Code,
            ResolveTextureOverrides(capi.Assets, capi.Logger, block),
            capi.Tesselator.GetTextureSource(block));

    capi.Tesselator.TesselateShape("HarvestStateShape", block.Code, shape,
                                   out MeshData mesh, textureSource, 0,
                                   climateColorMapIndex, seasonColorMapIndex);
    ApplyColorMapOverrides(block, mesh);
    meshes.Add(mesh);
    if (shape.Alternates != null) {
      foreach (CompositeShape alt in shape.Alternates) {
        capi.Tesselator.TesselateShape("Dispenser", block.Code, alt, out mesh,
                                       textureSource, 0, climateColorMapIndex,
                                       seasonColorMapIndex);
        ApplyColorMapOverrides(block, mesh);
        meshes.Add(mesh);
      }
    }
    _meshes = [..meshes];
  }

  /// <summary>
  /// If OverrideShapeColorMaps is true, replace every non-zero color map in the
  /// mesh with the block's default color map.
  /// </summary>
  /// <param name="block"></param>
  /// <param name="mesh"></param>
  private void ApplyColorMapOverrides(Block block, MeshData mesh) {
    if (!OverrideShapeColorMaps) {
      return;
    }
    byte climateColorMapIndex = 0;
    if (block.ClimateColorMapResolved != null) {
      climateColorMapIndex =
          (byte)(block.ClimateColorMapResolved.RectIndex + 1);
    }
    byte seasonColorMapIndex = 0;
    if (block.SeasonColorMapResolved != null) {
      seasonColorMapIndex = (byte)(block.SeasonColorMapResolved.RectIndex + 1);
    }
    for (int i = 0; i < mesh.ColorMapIdsCount; i++) {
      if (mesh.ClimateColorMapIds[i] > 0) {
        mesh.ClimateColorMapIds[i] = climateColorMapIndex;
      }
      if (mesh.SeasonColorMapIds[i] > 0) {
        mesh.SeasonColorMapIds[i] = seasonColorMapIndex;
      }
    }
  }

  public bool Matches(float ripeness) {
    return MinRipe <= ripeness && ripeness < EndRipe;
  }

  public bool Render(ITerrainMeshPool mesher,
                     ITesselatorAPI tessThreadTesselator, Block block,
                     BlockPos pos) {

    if (_meshes == null || _meshes.Length == 0) {
      return false;
    }
    int index = GameMath.MurmurHash3Mod(
        pos.X, (block.RandomizeAxes == EnumRandomizeAxes.XYZ) ? pos.Y : 0,
        pos.Z, _meshes.Length);
    mesher.AddMeshData(_meshes[index]);
    return true;
  }
}

public class OverlayTextureSource : ITexPositionSource {
  private readonly ICoreClientAPI _capi;
  private readonly AssetLocation _blockCode;
  private readonly Dictionary<string, CompositeTexture> _overlay;
  private readonly ITexPositionSource _def;

  public OverlayTextureSource(ICoreClientAPI capi, AssetLocation blockCode,
                              Dictionary<string, CompositeTexture> overlay,
                              ITexPositionSource def) {
    _capi = capi;
    _blockCode = blockCode;
    _overlay = overlay;
    _def = def;
  }

  public TextureAtlasPosition this[string textureCode] {
    get {
      if (_overlay != null &&
          _overlay.TryGetValue(textureCode, out CompositeTexture texture)) {
        texture.Bake(_capi.Assets);
        ITextureAtlasAPI atlas = _capi.BlockTextureAtlas;
        atlas.GetOrInsertTexture(
            texture.Baked.BakedName, out int id, out TextureAtlasPosition pos,
            () => atlas.LoadCompositeBitmap(
                new(texture.Baked.BakedName, "harvest textures", _blockCode)));
        return pos;
      }
      return _def[textureCode];
    }
  }

  public Size2i AtlasSize => _def.AtlasSize;
}
