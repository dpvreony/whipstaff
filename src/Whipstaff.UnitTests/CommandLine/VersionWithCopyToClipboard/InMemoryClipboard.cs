// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TextCopy;

namespace Whipstaff.UnitTests.CommandLine.VersionWithCopyToClipboard
{
    internal sealed class InMemoryClipboard : IClipboard
    {
        private string? _text;

        private byte[]? _image;

        private IReadOnlyList<string> _files = System.Array.Empty<string>();

        public Task<string?> GetTextAsync(CancellationToken cancellation = default)
        {
            return Task.FromResult(_text);
        }

        public string? GetText()
        {
            return _text;
        }

        public Task SetTextAsync(string text, CancellationToken cancellation = default)
        {
            _text = text;
            return Task.CompletedTask;
        }

        public void SetText(string text)
        {
            _text = text;
        }

        public Task<byte[]?> GetImageAsync(CancellationToken cancellation = default)
        {
            return Task.FromResult(_image);
        }

        public byte[]? GetImage()
        {
            return _image;
        }

        public Task SetImageAsync(byte[] png, CancellationToken cancellation = default)
        {
            _image = png;
            return Task.CompletedTask;
        }

        public void SetImage(byte[] png)
        {
            _image = png;
        }

        public Task<IReadOnlyList<string>> GetFilesAsync(CancellationToken cancellation = default)
        {
            return Task.FromResult(_files);
        }

        public IReadOnlyList<string> GetFiles()
        {
            return _files;
        }

        public Task SetFilesAsync(IEnumerable<string> paths, CancellationToken cancellation = default)
        {
            SetFiles(paths);
            return Task.CompletedTask;
        }

        public void SetFiles(IEnumerable<string> paths)
        {
            _files = new System.Collections.ObjectModel.ReadOnlyCollection<string>(new List<string>(paths));
        }
    }
}
