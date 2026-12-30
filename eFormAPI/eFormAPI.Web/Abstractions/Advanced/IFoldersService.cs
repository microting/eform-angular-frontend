// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using Microting.eFormApi.BasePn.Infrastructure.Models.Common;

namespace eFormAPI.Web.Abstractions.Advanced;

using Infrastructure.Models.Folders;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;

public interface IFoldersService
{
    Task<OperationDataResult<List<FolderDtoModel>>> Index();

    Task<OperationDataResult<List<FolderDtoModel>>> List();

    Task<OperationResult> Create(FolderCreateModel createModel);

    Task<OperationDataResult<FolderModel>> Read(int id);

    Task<OperationResult> Update(FolderUpdateModel folderUpdateModel);

    Task<OperationResult> Delete(int id);

    Task<OperationDataResult<List<CommonDictionaryModel>>> CommonDictionaryModel(bool fullname,
        List<int> filterFolderIds, bool getOnlyChildFolders);
}