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

#pragma once

#ifdef HEICFILETYPEPLUSIO_EXPORTS
#define HEICFILETYPEPLUSIO_API __declspec(dllexport)
#else
#define HEICFILETYPEPLUSIO_API __declspec(dllimport)
#endif

#include <stdint.h>
#include "libheif/heif.h"

#ifdef __cplusplus
extern "C" {
#endif // __cplusplus

typedef void(__stdcall* CopyErrorDetails)(const char* message);

enum class Status
{
    Ok,
    NullParameter,
    InvalidParameter,
    OutOfMemory,
    InvalidFile,
    UnsupportedFeature,
    UnsupportedFormat,
    DecodeFailed,
    BufferTooSmall,
    ColorInformationError,
    NoMatchingMetadata,
    MetadataError,
    EncodeFailed,
    UnknownYUVFormat,
    WriteError,
    UserCanceled,
    NoFtypBox,
    UnknownError
};

struct IOCallbacks
{
    int32_t(__stdcall* Read)(void* buffer, const size_t count);
    int32_t(__stdcall* Write)(const void* buffer, const size_t count);
    int32_t(__stdcall* Seek)(const int64_t position);
    int64_t(__stdcall* GetPosition)();
    int64_t(__stdcall* GetSize)();
};

// This must be kept in sync with YUVChromaSubsampling.cs.
enum class YUVChromaSubsampling
{
    Subsampling400,
    Subsampling420,
    Subsampling422,
    Subsampling444,
    IdentityMatrix
};

struct CICPColorData
{
    uint8_t colorPrimaries;
    uint8_t transferCharacteristics;
    uint8_t matrixCoefficients;
    uint8_t fullRange;
};

static_assert(sizeof(CICPColorData) == 4);

enum class ImageHandleColorProfileType
{
    NotPresent,
    Icc,
    Cicp
};

struct ImageHandleInfo
{
    int width;
    int height;
    int bitDepth;
    ImageHandleColorProfileType colorProfileType;
    bool hasAlpha;
    bool isAlphaChannelPremultiplied;
};

struct DecodedImageInfo
{
    heif_colorspace colorSpace;
    heif_chroma chroma;
    int width;
    int height;
};

enum class MetadataType
{
    Exif,
    Xmp
};

enum class EncoderPreset
{
    UltraFast = 0,
    SuperFast,
    VeryFast,
    Faster,
    Fast,
    Medium,
    Slow,
    Slower,
    VerySlow,
    Placebo
};

enum class EncoderTuning
{
    PSNR = 0,
    SSIM,
    FilmGrain,
    FastDecode,
    None
};

struct EncoderOptions
{
    int quality;
    YUVChromaSubsampling yuvFormat;
    EncoderPreset preset;
    EncoderTuning tuning;
    int tuIntraDepth;
};

HEICFILETYPEPLUSIO_API heif_context* __stdcall CreateContext();

HEICFILETYPEPLUSIO_API bool __stdcall DeleteContext(heif_context* context);

HEICFILETYPEPLUSIO_API bool __stdcall DeleteImageHandle(heif_image_handle* handle);

HEICFILETYPEPLUSIO_API bool __stdcall DeleteImage(heif_image* handle);

HEICFILETYPEPLUSIO_API Status __stdcall LoadFileIntoContext(
    heif_context* context,
    IOCallbacks* callbacks,
    const CopyErrorDetails copyErrorDetails);

HEICFILETYPEPLUSIO_API Status __stdcall GetPrimaryImage(
    heif_context* context,
    heif_image_handle** primaryImageHandle,
    ImageHandleInfo* info,
    const CopyErrorDetails copyErrorDetails);

HEICFILETYPEPLUSIO_API Status __stdcall DecodeImage(
    heif_image_handle* const imageHandle,
    heif_colorspace colorSpace,
    heif_chroma chroma,
    heif_image** outputImage,
    DecodedImageInfo* info);

HEICFILETYPEPLUSIO_API uint8_t* __stdcall GetHeifImageChannel(heif_image* image, heif_channel channel, int* channelStride);

HEICFILETYPEPLUSIO_API Status __stdcall GetICCProfileSize(heif_image_handle* imageHandle, size_t* size);

HEICFILETYPEPLUSIO_API Status __stdcall GetICCProfile(heif_image_handle* imageHandle, uint8_t* buffer, size_t bufferSize);

HEICFILETYPEPLUSIO_API Status __stdcall GetCICPColorData(heif_image_handle* imageHandle, CICPColorData* data);

HEICFILETYPEPLUSIO_API Status __stdcall GetMaxContentLightLevel(heif_image_handle* imageHandle, uint16_t* maxContentLightLevel);

HEICFILETYPEPLUSIO_API Status __stdcall GetMaxDisplayMasteringLuminance(heif_image_handle* imageHandle, double* maxDisplayMasteringLuminance);

HEICFILETYPEPLUSIO_API Status __stdcall GetMetadataId(heif_image_handle* imageHandle, MetadataType type, heif_item_id* id);

HEICFILETYPEPLUSIO_API Status __stdcall GetMetadataSize(heif_image_handle* imageHandle, heif_item_id id, size_t* size);

HEICFILETYPEPLUSIO_API Status __stdcall GetMetadata(heif_image_handle* imageHandle, heif_item_id id, uint8_t* buffer, size_t bufferSize);

HEICFILETYPEPLUSIO_API Status __stdcall CreateHeifImage(
    heif_colorspace colorSpace,
    heif_chroma chroma,
    int width,
    int height,
    int bitDepth,
    bool hasAlphaChannel,
    bool isAlphaChannelPremultiplied,
    heif_image** image);

HEICFILETYPEPLUSIO_API Status __stdcall SetHeifImageColorInfo(
    heif_image* image,
    const uint8_t* iccProfile,
    size_t iccProfileSize,
    const CICPColorData& cicp);

HEICFILETYPEPLUSIO_API Status __stdcall EncodeHeifImage(
    heif_context* context,
    heif_image* image,
    const EncoderOptions* options,
    heif_image_handle** encodedImage);

HEICFILETYPEPLUSIO_API Status __stdcall SetEncodedImageMetadata(
    heif_context* const context,
    heif_image_handle* const image,
    MetadataType type,
    const uint8_t* buffer,
    int bufferSize);

HEICFILETYPEPLUSIO_API Status __stdcall WriteEncodedImage(
    heif_context* context,
    IOCallbacks* callbacks);

HEICFILETYPEPLUSIO_API size_t __stdcall GetLibDe265VersionString(char* buffer, size_t length);

HEICFILETYPEPLUSIO_API size_t __stdcall GetLibHeifVersionString(char* buffer, size_t length);

HEICFILETYPEPLUSIO_API size_t __stdcall GetX265VersionString(char* buffer, size_t length);


#ifdef __cplusplus
}
#endif // __cplusplus
