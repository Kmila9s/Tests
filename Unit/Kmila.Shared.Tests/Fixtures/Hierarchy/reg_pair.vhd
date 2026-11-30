library ieee;
use ieee.std_logic_1164.all;

-- A non-leaf child: two reg_n of width W (its generic, passed on to reg_n).
entity reg_pair is
  generic ( W : integer := 4 );
  port (
    clk    : in  std_logic;
    d0, d1 : in  std_logic_vector(W-1 downto 0);
    q0, q1 : out std_logic_vector(W-1 downto 0)
  );
end entity reg_pair;

architecture struct of reg_pair is
begin
  r0 : entity work.reg_n generic map ( N => W ) port map ( clk => clk, d => d0, q => q0 );
  r1 : entity work.reg_n generic map ( N => W ) port map ( clk => clk, d => d1, q => q1 );
end architecture struct;
