function(grootscape_client_notices target)
 set(notices "Grootscape third-party notices\n\n")
 foreach(component IN LISTS ARGN)
  set(path "${PROJECT_SOURCE_DIR}/docs/third-party/${component}-notices.txt")
  set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS "${path}")
  file(READ "${path}" text)
  string(APPEND notices "${text}\n")
 endforeach()
 set(output "${PROJECT_BINARY_DIR}/client-licenses/${target}")
 configure_file("${PROJECT_SOURCE_DIR}/LICENSE" "${output}/LICENSE" COPYONLY)
 file(CONFIGURE OUTPUT "${output}/THIRD_PARTY_NOTICES" CONTENT "${notices}" @ONLY NEWLINE_STYLE LF)
 # TARGET_FILE_DIR does not create a target dependency under CMP0112 NEW.
 add_custom_target(${target}-notices ALL
  COMMAND "${CMAKE_COMMAND}" -E make_directory "$<TARGET_FILE_DIR:${target}>"
  COMMAND "${CMAKE_COMMAND}" -E copy_if_different "${output}/LICENSE" "${output}/THIRD_PARTY_NOTICES" "$<TARGET_FILE_DIR:${target}>"
  VERBATIM)
 add_dependencies(${target} ${target}-notices)
endfunction()

function(grootscape_native_host_notices)
 set(output "${PROJECT_SOURCE_DIR}/apps/macos/Sources/GrootscapeMac/Licenses")
 configure_file("${PROJECT_SOURCE_DIR}/LICENSE" "${output}/LICENSE" COPYONLY)
 file(CONFIGURE OUTPUT "${output}/THIRD_PARTY_NOTICES"
  CONTENT "Grootscape third-party notices\n\nThe Swift version host links the first-party native archive and uses Apple system frameworks. No SDL or other third-party product library is packaged by this host.\n"
  @ONLY NEWLINE_STYLE LF)
endfunction()
