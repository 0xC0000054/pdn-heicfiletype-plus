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

#include "VersionStrings.h"
#include "libheif/heif_version.h"
#include "libde265/de265-version.h"
#include "x265.h"
#include <algorithm>
#include <string_view>
#include <string.h>

size_t VersionStrings::GetLibDe265VersionString(char* buffer, size_t length)
{
    constexpr std::string_view versionString = LIBDE265_VERSION;

    size_t result = 0;

    if (buffer)
    {
        if (length >= versionString.size())
        {
            result = versionString.copy(buffer, versionString.size());
        }
    }
    else
    {
        result = versionString.size();
    }

    return result;
}

size_t VersionStrings::GetLibHeifVersionString(char* buffer, size_t length)
{
    constexpr std::string_view versionString = LIBHEIF_VERSION;

    size_t result = 0;

    if (buffer)
    {
        if (length >= versionString.size())
        {
            result = versionString.copy(buffer, versionString.size());
        }
    }
    else
    {
        result = versionString.size();
    }

    return result;
}

size_t VersionStrings::GetX265VersionString(char* buffer, size_t length)
{
    const size_t stringLength = std::char_traits<char>::length(x265_version_str);

    size_t result = 0;

    if (buffer)
    {
        if (length >= stringLength)
        {
            memcpy_s(buffer, length, x265_version_str, stringLength);
            result = std::min(length, stringLength);
        }
    }
    else
    {
        result = stringLength;
    }

    return result;
}
