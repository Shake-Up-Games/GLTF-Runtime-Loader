using GLTFRuntime;
using ShakeUpGames.Common3D;
using System.Text.Json.Nodes;

namespace GLTF_Runtime_Loader.Tests
{
    /// <summary>
    /// Tests for <c>bufferView.byteOffset</c>. glTF 2.0 section 5.11.2 (bufferView.byteOffset): "The offset into
    /// the buffer in bytes." <c>bufferView.schema.json</c> declares
    /// <c>"byteOffset": { "type": "integer", "minimum": 0, "default": 0 }</c> and requires only <c>buffer</c> and
    /// <c>byteLength</c>, so a buffer view that omits the property starts at the first byte of its buffer.
    /// </summary>
    public class BufferViewByteOffsetTests : IDisposable
    {
        private readonly string directory;

        public BufferViewByteOffsetTests()
        {
            directory = Path.Combine(Path.GetTempPath(), "gltf-runtime-loader-view-offset-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
        }

        public void Dispose() => Directory.Delete(directory, recursive: true);

        // The first nine floats are a hand-written triangle; the next nine are a different triangle. A view that
        // starts at the wrong place reads the wrong one.
        private static readonly float[] FirstTriangle = { 0f, 0f, 0f, 1f, 0f, 0f, 0f, 2f, 0f };
        private static readonly float[] SecondTriangle = { 5f, 6f, 7f, 8f, 9f, 10f, 11f, 12f, 13f };

        private const int TriangleByteLength = 9 * sizeof(float);

        /// <summary>
        /// Writes a one-triangle-sized glTF whose single buffer view has the given JSON fragment (for example
        /// <c>"byteOffset": 36,</c>, or nothing) in front of its <c>byteLength</c>, and loads it.
        /// </summary>
        private glTF Load(string byteOffsetProperty)
        {
            float[] all = FirstTriangle.Concat(SecondTriangle).ToArray();
            byte[] bytes = new byte[all.Length * sizeof(float)];
            System.Buffer.BlockCopy(all, 0, bytes, 0, bytes.Length);
            File.WriteAllBytes(Path.Combine(directory, "data.bin"), bytes);

            string json = $$"""
            {
              "asset": { "version": "2.0" },
              "buffers": [ { "uri": "data.bin", "byteLength": {{bytes.Length}} } ],
              "bufferViews": [ { "buffer": 0, {{byteOffsetProperty}} "byteLength": {{TriangleByteLength}} } ],
              "accessors": [ { "bufferView": 0, "componentType": 5126, "count": 3, "type": "VEC3" } ],
              "meshes": [ { "name": "Triangle", "primitives": [ { "attributes": { "POSITION": 0 } } ] } ]
            }
            """;
            File.WriteAllText(Path.Combine(directory, "test.gltf"), json);
            return new glTF(directory, "test.gltf");
        }

        // The POSITION data of the one primitive, flattened to x, y, z, x, y, z, ...
        private static float[] Positions(glTF result) =>
            result.Meshes["Triangle"].Primitives[0].Attributes[new VertexAttribute(PrimitiveAttributes.POSITION, null)]
                .SelectMany(vertex => (float[])vertex).ToArray();

        // The ByteOffset the loader reads for a view with the given JSON fragment, built directly over the same buffer.
        private int ByteOffsetOf(string byteOffsetProperty)
        {
            var bufferNode = JsonNode.Parse("""{ "uri": "data.bin", "byteLength": 72 }""")!;
            var buffer = new GLTFRuntime.Buffer(bufferNode, directory, GltfLoadOptions.Default);
            var viewNode = JsonNode.Parse($$"""{ "buffer": 0, {{byteOffsetProperty}} "byteLength": {{TriangleByteLength}} }""")!;
            return new BufferView(viewNode, new[] { buffer }).ByteOffset;
        }

        [Fact]
        public void BufferViewWithoutByteOffsetStartsAtTheFirstByteOfItsBuffer()
        {
            glTF result = Load(byteOffsetProperty: "");

            Assert.Equal(FirstTriangle, Positions(result));
            Assert.Equal(0, ByteOffsetOf(""));
        }

        [Fact]
        public void BufferViewWithAnExplicitByteOffsetStillReadsAtThatOffset()
        {
            string property = $"\"byteOffset\": {TriangleByteLength},";
            glTF result = Load(byteOffsetProperty: property);

            Assert.Equal(SecondTriangle, Positions(result));
            Assert.Equal(TriangleByteLength, ByteOffsetOf(property));
        }

        [Fact]
        public void BufferViewWithAnExplicitZeroByteOffsetReadsLikeOneWithoutTheProperty()
        {
            glTF result = Load(byteOffsetProperty: "\"byteOffset\": 0,");

            Assert.Equal(FirstTriangle, Positions(result));
            Assert.Equal(0, ByteOffsetOf("\"byteOffset\": 0,"));
        }
    }
}
