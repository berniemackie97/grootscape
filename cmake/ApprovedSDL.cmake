# The source archive is approved together with the notices in docs/third-party.
# Review the new archive and update this approval when changing the source pin.
if(NOT SDL3_ARCHIVE_SHA256 STREQUAL "e6a9c4e75de8fe719f922dddc208627f77754a502909f457a1355981f20c21e0")
 message(FATAL_ERROR "Unapproved SDL3 archive; review its license and notices before changing the approval")
endif()
