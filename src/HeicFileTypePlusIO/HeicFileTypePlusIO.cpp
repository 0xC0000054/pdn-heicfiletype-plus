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

// HeicFileTypePlusIO.cpp : Defines the exported functions for the DLL.
//

#include "HeicFileTypePlusIO.h"
#include "HeicEncoder.h"
#include "HeicMetadata.h"
#include "HeicReader.h"
#include "HeicWriter.h"
#include "VersionStrings.h"

namespace
{
    struct ScopedHeifContext
    {
        ScopedHeifContext()
        {
            context = CreateContext();
        }

        ~ScopedHeifContext()
        {
            DeleteContext(context);
        }

        heif_context* get()
        {
            return context;
        }

    private:
        heif_context* context;
    };

    Status AddImagePlane(heif_image* image, heif_channel channel, int width, int height, int bitDepth)
    {
        if (!image)
        {
            return Status::NullParameter;
        }

        heif_error error = heif_image_add_plane(image, channel, width, height, bitDepth);

        if (error.code != heif_error_Ok)
        {
            switch (error.code)
            {
            case heif_error_Memory_allocation_error:
                return Status::OutOfMemory;
            default:
                return Status::UnknownError;
            }
        }

        return Status::Ok;
    }
}

heif_context* __stdcall CreateContext()
{
    bool libheifInitialized = false;

    try
    {
        heif_init(nullptr);
        libheifInitialized = true;

        return heif_context_alloc();
    }
    catch (...)
    {
        if (libheifInitialized)
        {
            heif_deinit();
        }

        return nullptr;
    }
}

bool __stdcall DeleteContext(heif_context* context)
{
    heif_context_free(context);
    heif_deinit();

    return true;
}

bool __stdcall DeleteImageHandle(heif_image_handle* handle)
{
    heif_image_handle_release(handle);

    return true;
}

bool __stdcall DeleteImage(heif_image* handle)
{
    heif_image_release(handle);

    return true;
}

Status __stdcall LoadFileIntoContext(
    heif_context* context,
    IOCallbacks* callbacks,
    const CopyErrorDetails copyErrorDetails)
{
    return HeicReader::LoadFileIntoContext(context, callbacks, copyErrorDetails);
}

Status __stdcall GetPrimaryImage(
    heif_context* context,
    heif_image_handle** primaryImageHandle,
    ImageHandleInfo* info,
    const CopyErrorDetails copyErrorDetails)
{
    if (!context || !primaryImageHandle || !info)
    {
        return Status::NullParameter;
    }

    heif_error error = heif_context_get_primary_image_handle(context, primaryImageHandle);

    if (error.code != heif_error_Ok)
    {
        switch (error.code)
        {
        case heif_error_Memory_allocation_error:
            return Status::OutOfMemory;
        case heif_error_Unsupported_feature:
            if (copyErrorDetails)
            {
                copyErrorDetails(error.message);
            }
            return Status::UnsupportedFeature;
        case heif_error_Unsupported_filetype:
            return Status::UnsupportedFormat;
        case heif_error_Invalid_input:
        default:
            if (copyErrorDetails)
            {
                copyErrorDetails(error.message);
            }
            return Status::InvalidFile;
        }
    }

    info->width = heif_image_handle_get_width(*primaryImageHandle);
    info->height = heif_image_handle_get_height(*primaryImageHandle);
    info->bitDepth = heif_image_handle_get_luma_bits_per_pixel(*primaryImageHandle);

    switch (heif_image_handle_get_color_profile_type(*primaryImageHandle))
    {
    case heif_color_profile_type_prof:
    case heif_color_profile_type_rICC:
        info->colorProfileType = ImageHandleColorProfileType::Icc;
        break;
    case heif_color_profile_type_nclx:
        info->colorProfileType = ImageHandleColorProfileType::Cicp;
        break;
    case heif_color_profile_type_not_present:
    default:
        info->colorProfileType = ImageHandleColorProfileType::NotPresent;
        break;
    }

    info->hasAlpha = heif_image_handle_has_alpha_channel(*primaryImageHandle);
    info->isAlphaChannelPremultiplied = info->hasAlpha && heif_image_handle_is_premultiplied_alpha(*primaryImageHandle);

    return Status::Ok;
}

Status __stdcall DecodeImage(
    heif_image_handle* const imageHandle,
    heif_colorspace colorSpace,
    heif_chroma chroma,
    heif_image** outputImage,
    DecodedImageInfo* info)
{
    if (!imageHandle || !outputImage || !info)
    {
        return Status::NullParameter;
    }

    ScopedHeifDecodingOptions options(heif_decoding_options_alloc());

    if (!options)
    {
        return Status::OutOfMemory;
    }

    options->output_image_nclx_profile_passthrough = true;

    heif_error error = heif_decode_image(imageHandle, outputImage, colorSpace, chroma, options.get());

    if (error.code != heif_error_Ok)
    {
        switch (error.code)
        {
        case heif_error_Memory_allocation_error:
            return Status::OutOfMemory;
        default:
            return Status::DecodeFailed;
        }
    }

    info->colorSpace = heif_image_get_colorspace(*outputImage);
    info->chroma = heif_image_get_chroma_format(*outputImage);
    info->width = heif_image_get_primary_width(*outputImage);
    info->height = heif_image_get_primary_height(*outputImage);
    return Status::Ok;
}

uint8_t* __stdcall GetHeifImageChannel(heif_image* image, heif_channel channel, int* channelStride)
{
    return heif_image_get_plane(image, channel, channelStride);
}

Status __stdcall GetICCProfileSize(heif_image_handle* imageHandle, size_t* size)
{
    if (!imageHandle || !size)
    {
        return Status::NullParameter;
    }

    *size = heif_image_handle_get_raw_color_profile_size(imageHandle);

    return Status::Ok;
}

Status __stdcall GetICCProfile(heif_image_handle* imageHandle, uint8_t* buffer, size_t bufferSize)
{
    if (!imageHandle || !buffer)
    {
        return Status::NullParameter;
    }

    if (bufferSize < heif_image_handle_get_raw_color_profile_size(imageHandle))
    {
        return Status::BufferTooSmall;
    }

    heif_error error = heif_image_handle_get_raw_color_profile(imageHandle, buffer);

    if (error.code != heif_error_Ok)
    {
        switch (error.code)
        {
        case heif_error_Memory_allocation_error:
            return Status::OutOfMemory;
        default:
            return Status::ColorInformationError;
        }
    }

    return Status::Ok;
}

Status __stdcall GetCICPColorData(heif_image_handle* imageHandle, CICPColorData* data)
{
    if (!imageHandle || !data)
    {
        return Status::NullParameter;
    }

    heif_color_profile_nclx* nclxProfile;

    heif_error error = heif_image_handle_get_nclx_color_profile(imageHandle, &nclxProfile);

    if (error.code == heif_error_Ok)
    {
        data->colorPrimaries = nclxProfile->color_primaries;
        data->transferCharacteristics = nclxProfile->transfer_characteristics;
        data->matrixCoefficients = nclxProfile->matrix_coefficients;
        data->fullRange = nclxProfile->full_range_flag;

        heif_nclx_color_profile_free(nclxProfile);
    }
    else if (error.code == heif_error_Color_profile_does_not_exist)
    {
        data->colorPrimaries = heif_color_primaries_unspecified;
        data->transferCharacteristics = heif_transfer_characteristic_unspecified;
        data->matrixCoefficients = heif_matrix_coefficients_unspecified;
        data->fullRange = false;
    }
    else
    {
        switch (error.code)
        {
        case heif_error_Memory_allocation_error:
            return Status::OutOfMemory;
        default:
            return Status::ColorInformationError;
        }
    }

    return Status::Ok;
}

Status __stdcall GetMaxContentLightLevel(heif_image_handle* imageHandle, uint16_t* maxContentLightLevel)
{
    if (!imageHandle || !maxContentLightLevel)
    {
        return Status::NullParameter;
    }

    heif_content_light_level contentLightLevel{};

    if (!heif_image_handle_get_content_light_level(imageHandle, &contentLightLevel))
    {
        return Status::NoMatchingMetadata;
    }

    *maxContentLightLevel = contentLightLevel.max_content_light_level;
    return Status::Ok;
}

Status __stdcall GetMaxDisplayMasteringLuminance(heif_image_handle* imageHandle, double* maxMasteringDisplayColorVolume)
{
    if (!imageHandle || !maxMasteringDisplayColorVolume)
    {
        return Status::NullParameter;
    }

    heif_mastering_display_colour_volume masteringDisplayColorVolume{};

    if (!heif_image_handle_get_mastering_display_colour_volume(imageHandle, &masteringDisplayColorVolume))
    {
        return Status::NoMatchingMetadata;
    }

    heif_decoded_mastering_display_colour_volume decodedMDCV{};

    const heif_error error = heif_mastering_display_colour_volume_decode(&masteringDisplayColorVolume, &decodedMDCV);

    if (error.code != heif_error_Ok) 
    {
        return Status::NoMatchingMetadata;
    }

    *maxMasteringDisplayColorVolume = decodedMDCV.max_display_mastering_luminance;
    return Status::Ok;
}

Status __stdcall GetMetadataId(heif_image_handle* imageHandle, MetadataType type, heif_item_id* id)
{
    if (!imageHandle || !id)
    {
        return Status::NullParameter;
    }

    Status status;

    switch (type)
    {
    case MetadataType::Exif:
        status = GetExifMetadataID(imageHandle, id);
        break;
    case MetadataType::Xmp:
        status = GetXmpMetadataID(imageHandle, id);
        break;
    default:
        status = Status::InvalidParameter;
        break;
    }

    return status;
}

Status __stdcall GetMetadataSize(heif_image_handle* imageHandle, heif_item_id id, size_t* size)
{
    if (!imageHandle || !size)
    {
        return Status::NullParameter;
    }

    *size = heif_image_handle_get_metadata_size(imageHandle, id);
    return Status::Ok;
}

Status __stdcall GetMetadata(heif_image_handle* imageHandle, heif_item_id id, uint8_t* buffer, size_t bufferSize)
{
    if (!imageHandle || !buffer)
    {
        return Status::NullParameter;
    }

    if (bufferSize < heif_image_handle_get_metadata_size(imageHandle, id))
    {
        return Status::BufferTooSmall;
    }

    heif_error error = heif_image_handle_get_metadata(imageHandle, id, buffer);

    if (error.code != heif_error_Ok)
    {
        switch (error.code)
        {
        case heif_error_Memory_allocation_error:
            return Status::OutOfMemory;
        default:
            return Status::MetadataError;
        }
    }

    return Status::Ok;
}

Status __stdcall CreateHeifImage(
    heif_colorspace colorSpace,
    heif_chroma chroma,
    int width,
    int height,
    int bitDepth,
    bool hasAlphaChannel,
    bool isAlphaChannelPremultiplied,
    heif_image** image)
{
    if (!image)
    {
        return Status::NullParameter;
    }

    heif_image* tempImage = nullptr;

    heif_error error = heif_image_create(width, height, colorSpace, chroma, &tempImage);

    if (error.code != heif_error_Ok)
    {
        switch (error.code)
        {
        case heif_error_Memory_allocation_error:
            return Status::OutOfMemory;
        default:
            return Status::UnknownError;
        }
    }

    ScopedHeifImage scopedImage(tempImage);

    if (colorSpace == heif_colorspace_RGB)
    {
        if (chroma == heif_chroma_444)
        {
            Status status = AddImagePlane(scopedImage.get(), heif_channel_R, width, height, bitDepth);

            if (status != Status::Ok)
            {
                return status;
            }

            status = AddImagePlane(scopedImage.get(), heif_channel_G, width, height, bitDepth);

            if (status != Status::Ok)
            {
                return status;
            }

            status = AddImagePlane(scopedImage.get(), heif_channel_B, width, height, bitDepth);

            if (status != Status::Ok)
            {
                return status;
            }

            if (hasAlphaChannel)
            {
                status = AddImagePlane(scopedImage.get(), heif_channel_Alpha, width, height, bitDepth);

                if (status != Status::Ok)
                {
                    return status;
                }
            }
        }
        else if (chroma == heif_chroma_interleaved_RGB
            || chroma == heif_chroma_interleaved_RGBA
            || chroma == heif_chroma_interleaved_RRGGBB_BE
            || chroma == heif_chroma_interleaved_RRGGBBAA_BE
            || chroma == heif_chroma_interleaved_RRGGBB_LE
            || chroma == heif_chroma_interleaved_RRGGBBAA_LE)
        {
            Status status = AddImagePlane(scopedImage.get(), heif_channel_interleaved, width, height, bitDepth);

            if (status != Status::Ok)
            {
                return status;
            }
        }
        else
        {
            return Status::InvalidParameter;
        }
    }
    else if (colorSpace == heif_colorspace_monochrome)
    {
        if (chroma != heif_chroma_planar)
        {
            return Status::InvalidParameter;
        }

        Status status = AddImagePlane(scopedImage.get(), heif_channel_Y, width, height, bitDepth);

        if (status != Status::Ok)
        {
            return status;
        }

        if (hasAlphaChannel)
        {
            status = AddImagePlane(scopedImage.get(), heif_channel_Alpha, width, height, bitDepth);

            if (status != Status::Ok)
            {
                return status;
            }
        }
    }
    else if (colorSpace == heif_colorspace_YCbCr)
    {
        if (chroma != heif_chroma_420
            && chroma != heif_chroma_422
            && chroma != heif_chroma_444)
        {
            return Status::InvalidParameter;
        }

        Status status = AddImagePlane(scopedImage.get(), heif_channel_Y, width, height, bitDepth);

        if (status != Status::Ok)
        {
            return status;
        }

        int chromaWidth;

        switch (chroma)
        {
        case heif_chroma_420:
        case heif_chroma_422:
            chromaWidth = width / 2;
            break;
        case heif_chroma_444:
        default:
            chromaWidth = width;
            break;
        }

        int chromaHeight;

        switch (chroma)
        {
        case heif_chroma_420:
            chromaHeight = height / 2;
            break;
        case heif_chroma_422:
        case heif_chroma_444:
        default:
            chromaHeight = height;
            break;
        }

        status = AddImagePlane(scopedImage.get(), heif_channel_Cr, chromaWidth, chromaHeight, bitDepth);

        if (status != Status::Ok)
        {
            return status;
        }

        status = AddImagePlane(scopedImage.get(), heif_channel_Cb, chromaWidth, chromaHeight, bitDepth);

        if (status != Status::Ok)
        {
            return status;
        }

        if (hasAlphaChannel)
        {
            status = AddImagePlane(scopedImage.get(), heif_channel_Alpha, width, height, bitDepth);

            if (status != Status::Ok)
            {
                return status;
            }
        }
    }

    if (hasAlphaChannel && isAlphaChannelPremultiplied)
    {
        heif_image_set_premultiplied_alpha(scopedImage.get(), true);
    }

    *image = scopedImage.release();
    return Status::Ok;
}

Status __stdcall SetHeifImageColorInfo(heif_image* image, const uint8_t* iccProfile, size_t iccProfileSize, const CICPColorData& cicp)
{
    if (!image)
    {
        return Status::NullParameter;
    }

    Status status = Status::Ok;

    if (iccProfile && iccProfileSize)
    {
        status = AddICCProfileToImage(image, iccProfile, iccProfileSize);
    }

    if (status == Status::Ok)
    {
        // The CICP color data is always added to the image, it will be
        // stored in the HEVC VUI data if the image has an ICC color profile.
        status = AddNclxProfileToImage(image, cicp);
    }

    return status;
}

Status __stdcall EncodeHeifImage(
    heif_context* context,
    heif_image* image,
    const EncoderOptions* options,
    heif_image_handle** encodedImage)
{
    return HeicEncoder::EncodeImage(context, image, options, encodedImage);
}

Status __stdcall SetEncodedImageMetadata(
    heif_context* const context,
    heif_image_handle* const image,
    MetadataType type,
    const uint8_t* buffer,
    int bufferSize)
{
    Status status = Status::Ok;

    switch (type)
    {
    case MetadataType::Exif:
        status = AddExifToImage(context, image, buffer, bufferSize);
        break;
    case MetadataType::Xmp:
        status = AddXmpToImage(context, image, buffer, bufferSize);
        break;
    default:
        status = Status::InvalidParameter;
        break;
    }

    return status;
}

Status __stdcall WriteEncodedImage(heif_context* context, IOCallbacks* callbacks)
{
    return HeicWriter::WriteEncodedImage(context, callbacks);
}

size_t __stdcall GetLibDe265VersionString(char* buffer, size_t length)
{
    return VersionStrings::GetLibDe265VersionString(buffer, length);
}

size_t __stdcall GetLibHeifVersionString(char* buffer, size_t length)
{
    return VersionStrings::GetLibHeifVersionString(buffer, length);
}

size_t __stdcall GetX265VersionString(char* buffer, size_t length)
{
    return VersionStrings::GetX265VersionString(buffer, length);
}
