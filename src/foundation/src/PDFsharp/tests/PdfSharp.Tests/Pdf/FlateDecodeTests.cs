// PDFsharp - A .NET library for processing PDF
// See the LICENSE file in the solution root for more information.

using System;
using System.IO;
using System.IO.Compression;
using FluentAssertions;
using PdfSharp.Pdf.Filters;
using Xunit;

namespace PdfSharp.Tests.Pdf
{
    [Collection("PDFsharp")]
    public class FlateDecodeTests
    {
        [Fact]
        public void Adler32_matches_RFC_1950_reference_value()
        {
            // Well-known reference value: Adler-32("Wikipedia") = 0x11E60398.
            var data = "Wikipedia"u8.ToArray();
            FlateDecode.ComputeAdler32(data).Should().Be(0x11E60398u);
            FlateDecode.ComputeAdler32(Array.Empty<byte>()).Should().Be(1u);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(5552)]       // exactly one modulo run
        [InlineData(5553)]       // spills into a second run
        [InlineData(77_880)]     // the 295x88 RGB signature image that Acrobat dropped
        [InlineData(1_000_003)]  // large stream, odd length
        public void Encode_ends_with_Adler32_of_the_uncompressed_data(int length)
        {
            var data = CreateData(length);

            var encoded = new FlateDecode().Encode(data);

            encoded[0].Should().Be(0x78);
            var expected = FlateDecode.ComputeAdler32(data);
            var n = encoded.Length;
            var trailer = ((uint)encoded[n - 4] << 24) | ((uint)encoded[n - 3] << 16) | ((uint)encoded[n - 2] << 8) | encoded[n - 1];
            trailer.Should().Be(expected);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(77_880)]
        [InlineData(1_000_003)]
        public void Encode_output_round_trips_through_PDFsharp_Decode(int length)
        {
            var data = CreateData(length);
            var filter = new FlateDecode();

            var decoded = filter.Decode(filter.Encode(data), (FilterParms?)null);

            decoded.Should().Equal(data);
        }

#if NET6_0_OR_GREATER
        [Theory]
        [InlineData(0)]
        [InlineData(77_880)]
        [InlineData(1_000_003)]
        public void Encode_output_is_a_complete_zlib_stream(int length)
        {
            // ZLibStream verifies the Adler-32 trailer, unlike the raw DeflateStream PDFsharp decodes
            // with. Before the fix the trailer was missing, so strict readers saw a truncated stream.
            var data = CreateData(length);
            var encoded = new FlateDecode().Encode(data);

            using var input = new MemoryStream(encoded);
            using var zlib = new ZLibStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            zlib.CopyTo(output);

            output.ToArray().Should().Equal(data);
        }
#endif

        static byte[] CreateData(int length)
        {
            // Mostly zeros with some structure, like a signature image: compresses well but not trivially.
            var data = new byte[length];
            for (var i = 0; i < length; i++)
                data[i] = i % 97 < 5 ? (byte)(i * 31) : (byte)0;
            return data;
        }
    }
}
