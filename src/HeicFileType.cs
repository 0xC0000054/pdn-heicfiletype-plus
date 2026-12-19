// This file is part of pdn-heicfiletype-plus, a libheif-based HEIC
// FileType plugin for Paint.NET.
//
// Copyright (C) 2020, 2021, 2022, 2024, 2025, 2026 Nicholas Hayes
//
// pdn-heicfiletype-plus is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
//
// pdn-heicfiletype-plus is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with this program.  If not, see <http://www.gnu.org/licenses/>.

using PaintDotNet;
using PaintDotNet.FileTypes;
using PaintDotNet.IndirectUI;
using PaintDotNet.PropertySystem;
using System;

namespace HeicFileTypePlus
{
    public sealed class HeicFileTypePlusFactory : IFileTypeFactory
    {
        public IFileType[] CreateFileTypes(IFileTypeHost host)
        {
            return [new HeicFileTypePlusPlugin(host)];
        }
    }

    [PluginSupportInfo(typeof(PluginSupportInfo))]
    internal sealed class HeicFileTypePlusPlugin : PropertyBasedFileType
    {
        private static readonly string[] FileExtensions = [".heic", ".heif", ".hif"];

        private readonly IServiceProvider serviceProvider;

        internal HeicFileTypePlusPlugin(IFileTypeHost host)
            : base(
                host,
                "HEIC",
                FileTypeOptions.Create() with
                {
                    LoadExtensions = FileExtensions,
                    SaveExtensions = FileExtensions,
                    IsSavingConfigurable = true,
                    SupportsCancellationExceptions = true,
                    SupportsSavingLayers = false
                })
        {
            this.serviceProvider = host.Services;
        }

        protected override PropertyBasedFileTypeLoader OnCreatePropertyBasedLoader()
        {
            return new Loader(this);
        }

        private sealed class Loader(HeicFileTypePlusPlugin fileType) : PropertyBasedFileTypeLoader(fileType)
        {
            protected override IFileTypeDocument OnLoad(IPropertyBasedFileTypeLoadContext context)
            {
                IFileTypeDocument doc;

                long originalStreamPosition = context.Input.Position;

                try
                {
                    doc = HeicLoad.Load(context);
                }
                catch (NoFtypeBoxException ex)
                {
                    context.Input.Position = originalStreamPosition;

                    IFileTypeInfo? fileTypeInfo = FormatDetection.TryGetFileTypeInfo(context.Input, this.Services);

                    if (fileTypeInfo != null)
                    {
                        context.Input.Position = originalStreamPosition;
                        doc = fileTypeInfo.CreateInstance().CreateLoader().Load(context.Input);
                    }
                    else
                    {
                        throw new FormatException(ex.Message);
                    }
                }

                return doc;
            }
        }

        protected override PropertyBasedFileTypeSaver OnCreatePropertyBasedSaver()
        {
            return new Saver(this);
        }

        private sealed class Saver(HeicFileTypePlusPlugin fileType) : PropertyBasedFileTypeSaver(fileType)
        {
            private enum PropertyNames
            {
                Quality,
                Preset,
                Tuning,
                TUIntraDepth,
                YUVChromaSubsampling,
                ForumLink,
                GitHubLink,
                PluginVersion,
                LibHeifVersion,
                Lossless,
            }

            /// <summary>
            /// Add properties to the dialog
            /// </summary>
            protected override PropertyCollection OnCreateDefaultSaveProperties()
            {
                Property[] props =
                [
                    new Int32Property(PropertyNames.Quality, 90, 0, 100, false),
                    new BooleanProperty(PropertyNames.Lossless, false),
                    CreateChromaSubsampling(),
                    StaticListChoiceProperty.CreateForEnum(PropertyNames.Preset, EncoderPreset.Medium),
                    CreateTuning(),
                    new Int32Property(PropertyNames.TUIntraDepth, 1, 1, 4, false),
                    new UriProperty(PropertyNames.ForumLink, new Uri("https://forums.getpaint.net/topic/116873-heic-filetype-plus/")),
                    new UriProperty(PropertyNames.GitHubLink, new Uri("https://github.com/0xC0000054/pdn-heicfiletype-plus")),
                    new StringProperty(PropertyNames.PluginVersion),
                    new StringProperty(PropertyNames.LibHeifVersion),
                ];

                PropertyCollectionRule[] rules =
                [
                    new ReadOnlyBoundToBooleanRule(PropertyNames.Quality, PropertyNames.Lossless, false)
                ];

                return new PropertyCollection(props, rules);

                static StaticListChoiceProperty CreateChromaSubsampling()
                {
                    // The list is created manually because some of the YUVChromaSubsampling enumeration values
                    // are used for internal signaling.

                    object[] valueChoices =
                    [
                        YUVChromaSubsampling.Subsampling420,
                        YUVChromaSubsampling.Subsampling422,
                        YUVChromaSubsampling.Subsampling444
                    ];

                    int defaultChoiceIndex = Array.IndexOf(valueChoices, YUVChromaSubsampling.Subsampling422);

                    return new StaticListChoiceProperty(PropertyNames.YUVChromaSubsampling, valueChoices, defaultChoiceIndex);
                }

                static StaticListChoiceProperty CreateTuning()
                {
                    // The list is created manually so that the None value appears first.

                    object[] valueChoices =
                    [
                        EncoderTuning.None,
                        EncoderTuning.PSNR,
                        EncoderTuning.SSIM,
                        EncoderTuning.FilmGrain,
                        EncoderTuning.FastDecode,
                    ];

                    int defaultChoiceIndex = 0;

                    return new StaticListChoiceProperty(PropertyNames.Tuning, valueChoices, defaultChoiceIndex);
                }
            }

            /// <summary>
            /// Adapt properties in the dialog (DisplayName, ...)
            /// </summary>
            protected override ControlInfo OnCreateSaveOptionsUI(PropertyCollection props)
            {
                ControlInfo configUI = CreateDefaultSaveOptionsUI(props);

                configUI.SetPropertyControlValue(PropertyNames.Quality, ControlInfoPropertyNames.DisplayName, "Quality");

                PropertyControlInfo losslessPCI = configUI.FindControlForPropertyName(PropertyNames.Lossless)!;
                losslessPCI.ControlProperties[ControlInfoPropertyNames.DisplayName]!.Value = string.Empty;
                losslessPCI.ControlProperties[ControlInfoPropertyNames.Description]!.Value = "Lossless";

                PropertyControlInfo chromaSubsamplingInfo = configUI.FindControlForPropertyName(PropertyNames.YUVChromaSubsampling)!;
                chromaSubsamplingInfo.ControlProperties[ControlInfoPropertyNames.DisplayName]!.Value = "Chroma Subsampling";
                chromaSubsamplingInfo.SetValueDisplayName(YUVChromaSubsampling.Subsampling420, "4:2:0 (Best Compression)");
                chromaSubsamplingInfo.SetValueDisplayName(YUVChromaSubsampling.Subsampling422, "4:2:2");
                chromaSubsamplingInfo.SetValueDisplayName(YUVChromaSubsampling.Subsampling444, "4:4:4 (Best Quality)");

                PropertyControlInfo presetInfo = configUI.FindControlForPropertyName(PropertyNames.Preset)!;
                presetInfo.ControlProperties[ControlInfoPropertyNames.DisplayName]!.Value = "Encoding Speed / Quality";
                presetInfo.SetValueDisplayName(EncoderPreset.SuperFast, "Super Fast");
                presetInfo.SetValueDisplayName(EncoderPreset.VeryFast, "Very Fast");
                presetInfo.SetValueDisplayName(EncoderPreset.Faster, "Faster");
                presetInfo.SetValueDisplayName(EncoderPreset.Fast, "Fast");
                presetInfo.SetValueDisplayName(EncoderPreset.Medium, "Medium");
                presetInfo.SetValueDisplayName(EncoderPreset.Slow, "Slow");
                presetInfo.SetValueDisplayName(EncoderPreset.Slower, "Slower");
                presetInfo.SetValueDisplayName(EncoderPreset.VerySlow, "Very Slow");
                presetInfo.SetValueDisplayName(EncoderPreset.Placebo, "Placebo");

                PropertyControlInfo tuningInfo = configUI.FindControlForPropertyName(PropertyNames.Tuning)!;
                tuningInfo.ControlProperties[ControlInfoPropertyNames.DisplayName]!.Value = "Tuning";
                tuningInfo.SetValueDisplayName(EncoderTuning.None, "None");
                tuningInfo.SetValueDisplayName(EncoderTuning.PSNR, "PSNR");
                tuningInfo.SetValueDisplayName(EncoderTuning.SSIM, "SSIM");
                tuningInfo.SetValueDisplayName(EncoderTuning.FilmGrain, "Film Grain");
                tuningInfo.SetValueDisplayName(EncoderTuning.FastDecode, "Fast Decode");

                configUI.SetPropertyControlValue(PropertyNames.TUIntraDepth, ControlInfoPropertyNames.DisplayName, "TU Intra Depth");

                PropertyControlInfo forumLinkInfo = configUI.FindControlForPropertyName(PropertyNames.ForumLink)!;
                forumLinkInfo.ControlProperties[ControlInfoPropertyNames.DisplayName]!.Value = "More Info";
                forumLinkInfo.ControlProperties[ControlInfoPropertyNames.Description]!.Value = "Forum Discussion";

                PropertyControlInfo githubLinkInfo = configUI.FindControlForPropertyName(PropertyNames.GitHubLink)!;
                githubLinkInfo.ControlProperties[ControlInfoPropertyNames.DisplayName]!.Value = string.Empty;
                githubLinkInfo.ControlProperties[ControlInfoPropertyNames.Description]!.Value = "GitHub"; // GitHub is a brand name that should not be localized.

                PropertyControlInfo pluginVersionInfo = configUI.FindControlForPropertyName(PropertyNames.PluginVersion)!;
                pluginVersionInfo.ControlType.Value = PropertyControlType.Label;
                pluginVersionInfo.ControlProperties[ControlInfoPropertyNames.DisplayName]!.Value = string.Empty;
                pluginVersionInfo.ControlProperties[ControlInfoPropertyNames.Description]!.Value = VersionInfo.PluginVersion;

                PropertyControlInfo libheifVersionInfo = configUI.FindControlForPropertyName(PropertyNames.LibHeifVersion)!;
                libheifVersionInfo.ControlType.Value = PropertyControlType.Label;
                libheifVersionInfo.ControlProperties[ControlInfoPropertyNames.DisplayName]!.Value = string.Empty;
                libheifVersionInfo.ControlProperties[ControlInfoPropertyNames.Description]!.Value = VersionInfo.LibHeifVersion;

                return configUI;
            }

            protected override void OnSave(IPropertyBasedFileTypeSaveContext context)
            {
                int quality = context.Options.GetProperty<Int32Property>(PropertyNames.Quality)!.Value;
                bool lossless = context.Options.GetProperty<BooleanProperty>(PropertyNames.Lossless)!.Value;
                YUVChromaSubsampling chromaSubsampling = (YUVChromaSubsampling)context.Options.GetProperty(PropertyNames.YUVChromaSubsampling)!.Value!;
                EncoderPreset preset = (EncoderPreset)context.Options.GetProperty(PropertyNames.Preset)!.Value!;
                EncoderTuning tuning = (EncoderTuning)context.Options.GetProperty(PropertyNames.Tuning)!.Value!;
                int tuIntraDepth = context.Options.GetProperty<Int32Property>(PropertyNames.TUIntraDepth)!.Value;

                HeicSave.Save(context.Document,
                              context.Output,
                              quality,
                              lossless,
                              chromaSubsampling,
                              preset,
                              tuning,
                              tuIntraDepth,
                              context.ProgressCallback);
            }
        }
    }
}
