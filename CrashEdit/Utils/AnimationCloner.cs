using CrashEdit.Crash;
using OpenTK.Mathematics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;

namespace CrashEdit.CE
{
    internal static class AnimationCloner
    {
		private const float ExportScale = 409.6f;
		private const float TexturedColorMultiplier = 2f;
		private const bool ExportAnimatedTextures = false;
		private const int StaticTextureFrame = 0;
        private sealed class AtlasTile
        {
            public string Key = "";
            public Bitmap Image = null!;

            public int Left;
            public int Top;

            public int AtlasX;
            public int AtlasY;
        }


		private static int GetModelEID(
			NSF nsf,
			AnimationEntry anim,
			Frame frame)
		{
			// Crash Bandicoot 2
			if (!anim.IsNew)
				return frame.ModelEID;
		
			// Crash Bandicoot 3
			var models = GetCrash3ModelList(nsf, anim);
		
			if (models.Count == 0)
				return Entry.NullEID;
		
			// Automatic model selection
			if (anim.Frames.Count > 1 &&
				anim.Frames.Count == models.Count)
			{
				return models[
					anim.Frames.IndexOf(frame) % models.Count
				];
			}
		
			return models[0];
		}


		private static List<int> GetCrash3ModelList(
			NSF nsf,
			AnimationEntry anim)
		{
			List<int> models = new();
			if (anim != null && anim.IsNew)
			{
				foreach (var gool in nsf.GetEntries<GOOLEntry>())
				{
					foreach (var group in gool.FrameGroups)
					{
						if (group is VertexGroup3 vgroup)
						{
							if (anim.EID == vgroup.EID &&
								!models.Contains(vgroup.ModelEID))
							{
								models.Add(vgroup.ModelEID);
							}
						}
					}
				}
			}
			return models;
		}


		private static int ExportFramePLY(
			NSF nsf,
			Frame frame,
			ModelEntry model,
			int frameIndex,
			Dictionary<string, AtlasTile> tileMap,
			int atlasWidth,
			int atlasHeight,
			string filename)
		{
			var verts = frame.MakeVertices(model);
			var trans = new Vector3(
				frame.XOffset,
				frame.YOffset,
				frame.ZOffset
			) / 4f;
			var scale = new Vector3(
				model.ScaleX,
				model.ScaleY,
				model.ScaleZ
			) / (GameScales.ModelC1 * GameScales.AnimC1);
			var vertexLines = new List<string>();
			var faceLines = new List<string>();
			foreach (var tri in model.Triangles)
			{
				AtlasTile tile = tileMap["white"];
				bool renderTriangle = GLViewer.ProcessTextureInfoC2(
					GetTextureFrame(frameIndex),
					tri.Texture,
					tri.Animated,
					model.Textures,
					model.AnimatedTextures,
					out var info
				);
				if (!renderTriangle)
					continue;
				bool hasTexture = info != null;
				if (hasTexture)
				{
					tile = GetTile(nsf, model, info!, tileMap);
				}
				bool nocull =
					tri.Subtype == 0 ||
					tri.Subtype == 2;
				bool flip =
					(tri.Type == 2 ^ tri.Subtype == 3)
					&& !nocull;

				bool uvFlip =
					(tri.Type != 2 && !flip) ||
					(tri.Type == 2 && tri.Subtype == 1);

				int startIndex = vertexLines.Count;
				for (int i = 0; i < 3; i++)
				{
					int v_n = !flip ? i : 2 - i;
					var c = model.Colors[tri.Color[v_n]];
					var v = verts[
						tri.Vertex[v_n] +
						frame.SpecialVertexCount
					];
					var originalPos = (
						new Vector3(v.X, v.Z, v.Y) + trans
					) * scale;
					
					
					var pos = new Vector3(
						-originalPos.X,
						originalPos.Z,
						originalPos.Y
					) * ExportScale;
					// Color modulation
					float colorMultiplier = hasTexture
						? TexturedColorMultiplier
						: 1f;
					int r = Math.Clamp((int)(c.Red * colorMultiplier), 0, 255);
					int g = Math.Clamp((int)(c.Green * colorMultiplier), 0, 255);
					int b = Math.Clamp((int)(c.Blue * colorMultiplier), 0, 255);
					
					float pixelU = 0f;
					float pixelV = 0f;
					
					
					if (hasTexture)
					{
						// Original CrashEdit UV orientation
						int uvIndex = uvFlip ? 2 - i : i;
						int xoff =
							(1 << (2 - info!.ColorMode)) *
							64 * info.Segment;
						pixelU = uvIndex switch
						{
							0 => info.U1,
							1 => info.U2,
							2 => info.U3,
							_ => 0
						};
						pixelV = uvIndex switch
						{
							0 => info.V1,
							1 => info.V2,
							2 => info.V3,
							_ => 0
						};
						pixelU += xoff;
						pixelU -= tile.Left;
						pixelV -= tile.Top;
					}
					float u = (
						tile.AtlasX + pixelU + 0.5f
					) / atlasWidth;
					float t = 1f - (
						tile.AtlasY + pixelV + 0.5f
					) / atlasHeight;


					vertexLines.Add(
						FormattableString.Invariant(
							$"{pos.X:F8} {pos.Y:F8} {pos.Z:F8} {r} {g} {b} {u:F8} {t:F8}"
						)
					);
				}
				faceLines.Add(
					$"3 {startIndex} {startIndex + 1} {startIndex + 2}"
				);
			}
			using var writer = new StreamWriter(filename);
			writer.WriteLine("ply");
			writer.WriteLine("format ascii 1.0");
			writer.WriteLine($"element vertex {vertexLines.Count}");
			writer.WriteLine("property float x");
			writer.WriteLine("property float y");
			writer.WriteLine("property float z");
			writer.WriteLine("property uchar red");
			writer.WriteLine("property uchar green");
			writer.WriteLine("property uchar blue");
			writer.WriteLine("property float s");
			writer.WriteLine("property float t");
			writer.WriteLine($"element face {faceLines.Count}");
			writer.WriteLine("property list uchar uint vertex_indices");
			writer.WriteLine("end_header");
			foreach (string line in vertexLines)
				writer.WriteLine(line);
			foreach (string line in faceLines)
				writer.WriteLine(line);
			return faceLines.Count;
		}

		private static AtlasTile GetTile(
			NSF nsf,
			ModelEntry model,
			ModelTexture info,
			Dictionary<string, AtlasTile> tileMap)
		{
			if (info == null)
				return tileMap["white"];
			int mode = info.ColorMode;
			if (mode < 0 || mode > 2)
				throw new InvalidDataException(
					$"Unsupported texture mode: {mode}");

			int xoff = (1 << (2 - mode)) * 64 * info.Segment;
			int left = Math.Min(
				info.U1,
				Math.Min(info.U2, info.U3)) + xoff;
			int right = Math.Max(
				info.U1,
				Math.Max(info.U2, info.U3)) + xoff;
			int top = Math.Min(
				info.V1,
				Math.Min(info.V2, info.V3));
			int bottom = Math.Max(
				info.V1,
				Math.Max(info.V2, info.V3));




			int pageWidth = 256 << (2 - mode);
			left = Math.Clamp(left, 0, pageWidth - 1);
			right = Math.Clamp(right, 0, pageWidth - 1);
			top = Math.Clamp(top, 0, 127);
			bottom = Math.Clamp(bottom, 0, 127);
			int width = right - left + 1;
			int height = bottom - top + 1;
			int pageId = model.GetTPAG(info.Page);
			string key =
				$"{pageId}_{mode}_{info.ClutX}_" +
				$"{info.ClutY}_{info.BlendMode}_" +
				$"{left}_{top}_{width}_{height}";
			if (tileMap.TryGetValue(key, out var existing))
				return existing;
			var chunk = nsf.GetEntry<TextureChunk>(pageId);
			if (chunk == null)
				throw new InvalidDataException(
					$"Texture page not found: {pageId}");
			var bitmap = new Bitmap(
				width,
				height,
				PixelFormat.Format32bppArgb);
			for (int y = 0; y < height; y++)
			{
				for (int x = 0; x < width; x++)
				{
					int pixel = DecodeTexturePixel(
						chunk.Data,
						left + x,
						top + y,
						mode,
						info.ClutX,
						info.ClutY,
						info.BlendMode);
					bitmap.SetPixel(
						x, y, Color.FromArgb(pixel));
				}
			}
			var tile = new AtlasTile
			{
				Key = key,
				Image = bitmap,
				Left = left,
				Top = top
			};
			tileMap.Add(key, tile);
			return tile;
		}

		private static int GetTextureFrame(int frameIndex)
		{
			return ExportAnimatedTextures
				? frameIndex
				: StaticTextureFrame;
		}


		private static Bitmap BuildAtlas(
			Dictionary<string, AtlasTile> tileMap)
		{
			var tiles = tileMap.Values
				.OrderByDescending(t => t.Image.Height)
				.ThenByDescending(t => t.Image.Width)
				.ToList();
			long totalArea = 0;
			int widestTile = 1;
			foreach (var tile in tiles)
			{
				totalArea +=
					(long)tile.Image.Width *
					tile.Image.Height;
				widestTile = Math.Max(
					widestTile,
					tile.Image.Width);
			}
			int targetWidth = Math.Max(
				widestTile,
				(int)Math.Ceiling(Math.Sqrt(totalArea)));
			int cursorX = 0;
			int cursorY = 0;
			int rowHeight = 0;
			int usedWidth = 0;
			foreach (var tile in tiles)
			{
				int w = tile.Image.Width;
				int h = tile.Image.Height;
				if (cursorX > 0 &&
					cursorX + w > targetWidth)
				{
					cursorY += rowHeight;
					cursorX = 0;
					rowHeight = 0;
				}
				tile.AtlasX = cursorX;
				tile.AtlasY = cursorY;
				cursorX += w;
				rowHeight = Math.Max(rowHeight, h);
				usedWidth = Math.Max(usedWidth, cursorX);
			}
			var atlas = new Bitmap(
				Math.Max(1, usedWidth),
				Math.Max(1, cursorY + rowHeight),
				PixelFormat.Format32bppArgb);
			using (Graphics graphics = Graphics.FromImage(atlas))
			{
				graphics.CompositingMode =
					System.Drawing.Drawing2D.CompositingMode.SourceCopy;
				graphics.Clear(Color.Transparent);
				foreach (var tile in tiles)
				{
					graphics.DrawImageUnscaled(
						tile.Image,
						tile.AtlasX,
						tile.AtlasY);
				}
			}
			return atlas;
		}

		public static void Export(
			NSF nsf,
			AnimationEntry animation,
			string directory)
		{
			Directory.CreateDirectory(directory);
			var log = new StringBuilder();
			log.AppendLine($"Animation: {animation.EName}");
			log.AppendLine($"Frames: {animation.Frames.Count}");
			//if (animation.IsNew)
			//	throw new NotSupportedException(
			//		"Crash 3 model resolution is not implemented yet.");
			var tileMap = new Dictionary<string, AtlasTile>();
			var white = new Bitmap(
				1, 1, PixelFormat.Format32bppArgb);
			white.SetPixel(0, 0, Color.White);
			tileMap.Add("white", new AtlasTile
			{
				Key = "white",
				Image = white
			});
			try
			{
				// PASS 1: Collect all textures
				for (int i = 0; i < animation.Frames.Count; i++)
				{
					var frame = animation.Frames[i];
					var model = nsf.GetEntry<ModelEntry>(
						GetModelEID(nsf, animation, frame));
					if (model == null)
						throw new InvalidDataException(
							$"Model not found for frame {i}");
					foreach (var tri in model.Triangles)
					{
						if (!GLViewer.ProcessTextureInfoC2(
							GetTextureFrame(i),
							tri.Texture,
							tri.Animated,
							model.Textures,
							model.AnimatedTextures,
							out var info))
						{
							continue;
						}
						GetTile(nsf, model, info, tileMap);
					}
				}
				// PASS 2: Build and save texture atlas
				using var atlas = BuildAtlas(tileMap);
				atlas.Save(
					Path.Combine(directory, "0.png"),
					ImageFormat.Png);
				log.AppendLine(
					$"Atlas: {atlas.Width}x{atlas.Height}");
				log.AppendLine(
					$"Unique tiles: {tileMap.Count}");
				log.AppendLine(
					$"Atlas RGBA memory: " +
					$"{atlas.Width * (long)atlas.Height * 4} bytes");
				// PASS 3: Export geometry
				for (int i = 0; i < animation.Frames.Count; i++)
				{
					var frame = animation.Frames[i];
					var model = nsf.GetEntry<ModelEntry>(
						GetModelEID(nsf, animation, frame));
					if (model == null)
						throw new InvalidDataException(
							$"Model not found for frame {i}");
					string filename = Path.Combine(
						directory,
						$"{i}.ply");
					int triangles = ExportFramePLY(
						nsf,
						frame,
						model,
						i,
						tileMap,
						atlas.Width,
						atlas.Height,
						filename);
					log.AppendLine(
						$"Frame {i:D3} | " +
						$"Model: {model.EName} | " +
						$"Triangles: {triangles} | " +
						$"Vertices: {triangles * 3}");
				}
				File.WriteAllText(
					Path.Combine(directory, "debug.txt"),
					log.ToString());
			}
			finally
			{
				foreach (var tile in tileMap.Values)
					tile.Image.Dispose();
			}
		}


        private static int DecodeTexturePixel(
            byte[] data,
            int u,
            int v,
            int mode,
            int clutX,
            int clutY,
            int blendMode)
        {
            short raw;

            if (mode == 0)
            {
                int index = data[u / 2 + v * 512];

                index = (u & 1) == 0
                    ? index & 15
                    : index >> 4;

                raw = BitConv.FromInt16(
                    data,
                    clutY * 512 +
                    (clutX * 16 + index) * 2
                );
            }
            else if (mode == 1)
            {
                int index = data[u + v * 512];

                raw = BitConv.FromInt16(
                    data,
                    clutY * 512 +
                    (clutX * 16 + index) * 2
                );
            }
            else
            {
                raw = BitConv.FromInt16(
                    data,
                    u * 2 + v * 512
                );
            }

            return PixelConv.Convert5551_8888(
                raw, blendMode);
        }
    }
}