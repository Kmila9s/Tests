-- Package constants initialised by integer expressions over earlier constants (found while
-- preparing the generic packages of C24b: before, only a literal value was read).
package pcp is
  constant WIDTH : natural := 8;
  constant C1 : natural := 2 ** WIDTH - 1;
  constant C2 : natural := WIDTH * 2;
  constant C3 : natural := 2 ** 8 - 1;
  constant C4 : natural := 2 ** WIDTH;
  constant C5 : natural := WIDTH - 1;
  constant C6 : natural := C2 + 1;
end package;
use work.pcp.all;
entity pkg_constants is
end entity;
architecture sim of pkg_constants is
  signal s1, s2, s3, s4, s5, s6 : natural := 0;
begin
  s1 <= C1; s2 <= C2; s3 <= C3; s4 <= C4; s5 <= C5; s6 <= C6;
end architecture;
