-- v3.3.2 D (H5, from h4_report_location): an instance without a port map (an entity without ports) was dropped in
-- silence. Three forms: entity instantiation, a component the architecture declares, a component of a package.
package h5_comps is
  component h5_leaf is end component;
end package;

entity h5_leaf is end;
architecture a of h5_leaf is
  signal n : integer := 0;
begin
  process
  begin
    wait for 1 ns;
    n <= n + 1;
    if n < 4 then wait for 0 ns; end if;
  end process;
end;

use work.h5_comps.all;
entity h5_instance_without_port_map is end;
architecture a of h5_instance_without_port_map is
  component h5_leaf is end component;
begin
  e : entity work.h5_leaf;
  c : component h5_leaf;
  p : h5_leaf;
end;
