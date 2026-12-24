#include <stdint.h>
#include <stddef.h>
typedef struct {
    const char *key;
    const char *value;
} DMKeyValuePair;
int32_t parse_config(const char *config);
int32_t run_network_instance(const char *config);
int32_t retain_network_instance(const char *const *names, size_t count);
int32_t collect_network_infos(DMKeyValuePair *infos, size_t count);
void free_string(const char *value);
