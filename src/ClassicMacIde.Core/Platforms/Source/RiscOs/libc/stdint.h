#ifndef CMS_RISCOS_STDINT_H
#define CMS_RISCOS_STDINT_H
typedef signed char int8_t;
typedef unsigned char uint8_t;
typedef short int16_t;
typedef unsigned short uint16_t;
typedef int int32_t;
typedef unsigned int uint32_t;
typedef long long int64_t;
typedef unsigned long long uint64_t;
typedef long long intmax_t;
typedef unsigned long long uintmax_t;
typedef int intptr_t;
typedef unsigned int uintptr_t;
typedef unsigned int uint_fast8_t, uint_fast16_t, uint_fast32_t;
typedef int int_fast8_t, int_fast16_t, int_fast32_t;
#define SIZE_MAX 4294967295U
#define INT8_MIN (-128)
#define INT16_MIN (-32767 - 1)
#define INT32_MIN (-INT32_MAX - 1)
#define INT8_MAX 127
#define INT16_MAX 32767
#define INT32_MAX 2147483647
#define UINT8_MAX 255
#define UINT16_MAX 65535
#define UINT32_MAX 4294967295U
#endif
