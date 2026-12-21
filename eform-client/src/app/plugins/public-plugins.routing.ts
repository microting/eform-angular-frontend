import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
// BEGIN GENERATED PUBLIC ROUTE IMPORTS
// END GENERATED PUBLIC ROUTE IMPORTS

// Anonymous plugin routes under /p/; GENERATED blocks are owned by scripts/collect-public-routes.mjs (see its header).
export const routes: Routes = [
  // BEGIN GENERATED PUBLIC ROUTES
  // END GENERATED PUBLIC ROUTES
// INSERT PUBLIC ROUTES HERE
];

@NgModule({
  imports: [RouterModule.forChild(routes)],
  exports: [RouterModule],
})
export class PublicPluginsRouting {}
